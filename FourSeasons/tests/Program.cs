using FourSeasons;
using FourSeasons.Core;

var failures = 0;
void Check(bool ok, string what) { if (!ok) failures++; Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); }
bool Near(double a, double b, double e = 1e-6) => Math.Abs(a - b) <= e;

var rates = new[] { 1.25, 1.0, 0.75, 0.2 };
var c = new SeasonCalendar(12, rates);

Check(c.SeasonOf(1) == Season.Spring && c.SeasonOf(12) == Season.Spring && c.SeasonOf(13) == Season.Summer, "season changes on day 13");
Check(c.SeasonOf(48) == Season.Winter && c.SeasonOf(49) == Season.Spring, "year wraps after day 48");
Check(c.DayOfSeason(1) == 1 && c.DayOfSeason(12) == 12 && c.DayOfSeason(13) == 1, "day of season");
Check(c.SeasonOf(0) == Season.Spring && c.DayOfSeason(0) == 1, "day 0, before the clock has loaded, is safe");

Check(Near(c.GrowthClock(1), 0) && Near(c.GrowthClock(13), 15) && Near(c.GrowthClock(49), 38.4), "growth clock totals");
var inverse = true; var monotonic = true; var last = -1.0;
for (var d = 1.0; d < 500; d += 0.037) {
  var g = c.GrowthClock(d);
  inverse &= Near(c.DayAtGrowthClock(g), d, 1e-6); monotonic &= g > last; last = g;
}
Check(inverse, "growth clock inverse round-trips over 500 days");
Check(monotonic, "growth clock always moves forward");

Check(c.SnowLevel(1, 3) == 0 && c.SnowLevel(2, 3) == 0, "a new game does not start with melting snow");
Check(c.SnowLevel(36.9, 3) == 0 && c.SnowLevel(41, 3) == 1 && c.SnowLevel(48.9, 3) == 1, "snow covers winter");
Check(c.SnowLevel(50, 3) is > 0 and < 1 && c.SnowLevel(53, 3) == 0, "snow melts in early spring");
Check(c.AutumnLevel(24.9, 3) == 0 && c.AutumnLevel(35, 3) == 1 && c.AutumnLevel(45, 3) == 0 && c.AutumnLevel(50, 3) == 0, "autumn color comes and goes");
var jump = 0f;
for (var d = 1.0; d < 200; d += 0.01) jump = Math.Max(jump, Math.Max(Math.Abs(c.SnowLevel(d + .01, 3) - c.SnowLevel(d, 3)), Math.Abs(c.AutumnLevel(d + .01, 3) - c.AutumnLevel(d, 3))));
Check(jump < 0.02, $"visual levels never jump (largest step {jump:0.0000})");
Check(new SeasonCalendar(1, rates).SnowLevel(4.99, 3) > 0.9, "one-day seasons with long transitions still work");

// Triggers, compared against how long the growth should take on the clock.
var day = 1.0; var fired = new List<(string, double)>();
var q = new GrowthTriggerQueue(c, () => day);
var spring = q.Create(() => fired.Add(("spring", day)), 10); spring.Resume();
var paused = q.Create(() => fired.Add(("paused", day)), 5); paused.Resume();
Check(Near(spring.DaysLeft, 8, 1e-4), "10 growth days take 8 real days in spring");
const double tick = 1 / 1000.0; var sawPause = false;
for (var t = 0; t < 20000; t++) {
  day = 1 + t * tick; q.Tick();
  if (t == 2000) { paused.Pause(); sawPause = Near(paused.Progress, 0.5, 1e-4); }
  if (t == 5000) paused.Resume();
}
Check(sawPause, "half grown when paused");
Check(fired.Count == 2 && Near(fired[0].Item2, 8, .002) && Near(fired[1].Item2, 9, .002), "both finish on time, once: " + string.Join(" ", fired));
Check(spring.Finished && spring.Progress == 1f, "finished trigger reports full progress");

day = 37; var winter = q.Create(() => { }, 7); winter.Resume(); day = 49;
Check(Near(winter.Progress, 2.4 / 7, 1e-4), "a 7-day crop gets 2.4 days of growth in a whole winter");
var saved = winter.Progress; var loaded = q.Create(() => { }, 7); loaded.FastForwardProgress(saved); loaded.Resume();
Check(Near(loaded.Progress, saved, 1e-5) && Near(loaded.DaysLeft, winter.DaysLeft, 1e-3), "progress survives save and load");
var instant = 0; var ff = q.Create(() => instant++, 7); ff.Resume(); ff.FastForwardProgress(1f); q.Tick();
Check(instant == 1 && ff.Finished && !ff.InProgress, "fast-forward finishes once");
ff.Reset(); Check(!ff.Finished && ff.Progress == 0f, "reset starts over");

// One trigger's action pausing another that is due in the same tick.
day = 100; var ran = false; var b = q.Create(() => ran = true, 1); var a = q.Create(() => b.Pause(), 1); a.Resume(); b.Resume();
day = 103; q.Tick(); Check(!ran && !b.Finished, "a plant removed earlier in the tick does not grow");

// Two players simulating the same days must fire everything on the same tick, in the same order.
List<int> Simulate() {
  var now = 1.0; var log = new List<int>(); var queue = new GrowthTriggerQueue(new SeasonCalendar(12, rates), () => now); var r = new Random(5);
  for (var i = 0; i < 3000; i++) { var id = i; queue.Create(() => log.Add(id), 1 + (float) r.NextDouble() * 30).Resume(); }
  for (var t = 0; t < 60000; t++) { now = 1 + t / 1000.0; queue.Tick(); log.Add(-1); }
  return log;
}
Check(Simulate().SequenceEqual(Simulate()), "two simulations stay identical");

Check(LeafRule.IsLeaf(67, 87, 46) && LeafRule.IsLeaf(64, 66, 26) && LeafRule.IsLeaf(40, 63, 34) && LeafRule.IsLeaf(68, 82, 33), "oak, maple, pine and mangrove leaves are leaves");
Check(!LeafRule.IsLeaf(255, 255, 255) && !LeafRule.IsLeaf(233, 223, 186) && !LeafRule.IsLeaf(215, 127, 52), "bark and carrots are not");
Check(!LeafRule.IsLeaf(93, 75, 22) && !LeafRule.IsLeaf(122, 100, 0), "drying leaves are not");

var noise = SnowBlend.TileableNoise(512, 8, 1234);
Check(noise.Min() >= 0 && noise.Max() <= 1, "noise range");
var seam = 0f; var inside = 0f;
for (var i = 0; i < 512; i++) { seam = Math.Max(seam, Math.Abs(noise[i * 512] - noise[i * 512 + 511])); inside = Math.Max(inside, Math.Abs(noise[i * 512 + 200] - noise[i * 512 + 201])); }
Check(seam < 3 * inside + .02, "noise has no visible seam");
Check(noise.All(n => SnowBlend.Coverage(0, n) == 0 && SnowBlend.Coverage(1, n) == 1), "no snow at 0, full cover at 1");

// The game's light at each time of day (Sun.blueprint.json), with this mod's winter tint and intensity.
var lights = new (string name, float[] sun, float power, float angle, float[] sky)[] {
    ("sunrise", [1f, .929f, .8f], 1.2f, 32, [.098f, .301f, .479f]), ("day", [1f, .963f, .85f], 1.1f, 45, [.624f, .631f, .973f]),
    ("sunset", [1f, .831f, .514f], 1.3f, 30, [.651f, .126f, .371f]), ("night", [0f, .325f, 1f], 1.2f, 45, [.258f, .407f, 1f])
};
float[] Lit(float[] surface, float[] sun, float power, float facing, float[] sky, float softening) {
  float[] A((float r, float g, float b) c) => [c.r, c.g, c.b];
  var s = A(SeasonLight.Soften(sun[0], sun[1], sun[2], softening));
  var a = A(SeasonLight.Soften(sky[0], sky[1], sky[2], softening));
  float[] tint = [.88f, .90f, .92f];
  return surface.Select((c, i) => c * (s[i] * tint[i] * power * .88f * facing + a[i])).ToArray();
}
const float shaders = 2 * SeasonLight.NeutralShade / 255f * 2 * 140 / 255f;
float[] ground = [SeasonLight.GroundSnowRed / 255f * shaders, SeasonLight.GroundSnowGreen / 255f * shaders, SeasonLight.GroundSnowBlue / 255f * shaders];
float[] leaf = [SeasonLight.LeafSnowRed, SeasonLight.LeafSnowGreen, SeasonLight.LeafSnowBlue];
foreach (var (name, sun, power, angle, sky) in lights) {
  var flat = Lit(ground, sun, power, MathF.Sin(angle * MathF.PI / 180), sky, .8f);
  var facing = Lit(leaf, sun, power, 1, sky, .8f);
  Console.WriteLine($"      {name}: ground {string.Join(" ", flat.Select(c => c.ToString("0.00")))}, leaves in full sun {string.Join(" ", facing.Select(c => c.ToString("0.00")))}");
  Check(flat.Max() < .95 && facing.Max() < 1.15, name + ": snow stays below the glow");
}
var noon = Lit(ground, lights[1].sun, 1.1f, .707f, lights[1].sky, .8f);
Check(noon.Min() > .7 && noon.Max() / noon.Min() < 1.12, "snow is bright and close to white by day");
var dusk = Lit(ground, lights[2].sun, 1.3f, .5f, lights[2].sky, .8f);
Check(dusk[0] / dusk[1] < 1.3, "snow is not red at sunset");
Check(SeasonLight.Soften(.65f, .13f, .37f, 0) == (.65f, .13f, .37f), "spring and summer light is the game's own");

Console.WriteLine(failures == 0 ? "All passed" : failures + " FAILED");
return failures;
