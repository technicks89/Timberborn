using System.Collections;
using System.Collections.Immutable;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using FactionsTogether;
using FactionsTogether.Core;
using Newtonsoft.Json.Linq;
using Timberborn.AssetSystem;
using Timberborn.Modding;
using Timberborn.SerializationSystem;

// Without arguments: runs the checks on made-up mods.
// With mod folders as arguments: also checks that those mods stop affecting each other.
var failures = 0;
void Check(bool ok, string what) {
  if (!ok) { failures++; }
  Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
}

// --- Which mods are set aside ---
ModFacts M(int order, string id, string[] requires, params string[] factions) =>
    new() { Order = order, Id = id, Requires = requires, Factions = factions };
var mods = new[] {
    M(0, "Harmony", []), M(1, "Scripts", ["Harmony"]),
    M(2, "Ember", ["Scripts"], "Ember"), M(3, "Leaf", ["Scripts"], "Leaf"), M(4, "Charcoal", ["Ember"], "Charcoal"),
    M(5, "EmberFood", ["ember"]), M(6, "BothPlatforms", ["Ember", "Leaf"]), M(7, "Ladders", ["Harmony"]),
    M(8, "Loop", ["Loop", "Missing"])
};
string Aside(string faction, params string[] never) =>
    string.Join(",", IsolationPlan.ModsToSetAside(mods, faction, never).Order());
Check(Aside("Folktails") == "2,3,4,5,6", "base faction: every faction mod and its add-ons go");
Check(Aside("Ember") == "3,4", "add-ons of the played faction stay");
Check(Aside("Leaf") == "2,4,5", "an add-on shared with the played faction stays");
Check(Aside("Charcoal") == "3", "a faction built on another keeps it, and its add-ons");
Check(Aside("Folktails", "ember") == "3,4", "NeverSetAside is respected");

// --- Reading files ---
Check(BlueprintFacts.FactionId("""{ "FactionSpec": { "Id": "X", }, // note""" + "\n}") == "X", "reads loosely written blueprints");
Check(BlueprintFacts.FactionId("""{ "FactionSpec": { "Avatar": "a/b" } }""") == null, "a partial faction file defines nothing");
Check(BlueprintFacts.FactionId("""{ "FactionSpec": """) == null, "a broken blueprint is skipped");
Stream Save(string world) {
  var stream = new MemoryStream();
  using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true)) {
    using var writer = new StreamWriter(zip.CreateEntry("world.json").Open());
    writer.Write(world);
  }
  stream.Position = 0;
  return stream;
}
Check(SaveFaction.Read(Save("""{"Entities":[{"Singletons":1}],"Singletons":{"A":{"Id":"no"},"FactionService":{"Id":"Leaf"}}}""")) == "Leaf", "reads the faction of a save");
Check(SaveFaction.Read(Save("""{"Singletons":{}}""")) == null, "a save without a faction gives nothing");
var settings = Settings.Parse(File.ReadAllText(Path.Combine(Root(), "../mod/settings.json")));
Check(settings.DoNothingWhenEnabled.Length == 2 && settings.NeverSetAside.Length == 0, "shipped settings are readable");

// --- Against the game's own file lists ---
var temp = Directory.CreateTempSubdirectory("factions-together-");
try {
  void Put(string path, string text) {
    var full = Path.Combine(temp.FullName, path);
    Directory.CreateDirectory(Path.GetDirectoryName(full)!);
    File.WriteAllText(full, text);
  }
  Put("A/Factions/Faction.A.blueprint.json", """{"FactionSpec":{"Id":"A","Logo":"Sprites/ALogo"}}""");
  Put("A/Tutorials/T.blueprint.json", """{"T":{"By":"A"}}""");
  Put("A/Sprites/ALogo.png", ""); Put("A/Sprites/Shared.png", ""); Put("A/Localizations/enUS.csv", "");
  Put("B/Factions/Faction.B.blueprint.json", """{"FactionSpec":{"Id":"B"}}""");
  Put("B/Tutorials/T.blueprint.json", """{"T":{"By":"B"}}"""); Put("B/Sprites/Shared.png", "");
  Put("Patch/Factions/Faction.Folktails.blueprint.json", """{"FactionSpec":{"Id":"Folktails"}}""");
  Put("Patch/Factions/Faction.A.optional.blueprint.json", """{"FactionSpec":{"Id":"A"}}""");
  foreach (var name in new[] { "A", "B", "Patch" }) {
    Put(name + "/manifest.json", new JObject {
        ["Name"] = name, ["Id"] = name, ["Version"] = "1.0", ["MinimumGameVersion"] = "1.0", ["Description"] = ""
    }.ToString());
  }
  var game = new Game(["A", "B", "Patch"], name => Path.Combine(temp.FullName, name));
  var before = game.Everything();
  var isolator = new FactionIsolator(new ModFiles(game.Loader), new Settings());
  isolator.PrepareFor("A");
  Check(game.Sources("tutorials/t.blueprint") == "A" && game.Sources("sprites/shared") == "A", "only the played faction's files remain");
  Check(game.Sources("factions/faction.b.blueprint") == "B", "other factions can still be unlocked");
  isolator.PrepareFor("Folktails");
  Check(game.Sources("tutorials/t.blueprint") == "" && game.Sources("sprites/alogo") == "A", "base faction sees no faction mod, except its logo");
  Check(game.Sources("factions/faction.folktails.blueprint") == "Patch", "a patch for a base faction stays");
  Check(game.Sources("localizations/enus") == "A", "translations stay");
  isolator.ShowEverything();
  Check(game.Everything() == before, "everything comes back, in the original order");
  isolator = new FactionIsolator(new ModFiles(game.Loader), new Settings { DoNothingWhenEnabled = ["patch"] });
  isolator.PrepareFor("A");
  Check(game.Everything() == before, "nothing is hidden when a mixing mod is enabled");
} finally {
  temp.Delete(true);
}

// --- Real mods ---
if (args.Length > 1) {
  var all = new Game(args, path => path);
  var isolator = new FactionIsolator(new ModFiles(all.Loader), new Settings());
  var shared = all.Paths().Count(path => all.Sources(path).Contains(','));
  Check(shared > 0, $"together, these mods fight over {shared} files");
  var factions = args.SelectMany(dir => Directory.GetFiles(dir, "*.blueprint.json", SearchOption.AllDirectories)
      .Where(file => !file.Contains(".optional.")).Select(file => (dir, id: BlueprintFacts.FactionId(File.ReadAllText(file)))))
      .Where(found => found.id != null).Append((dir: "", id: "Folktails")).Append((dir: "", id: "IronTeeth"));
  foreach (var (dir, id) in factions) {
    var watch = System.Diagnostics.Stopwatch.StartNew();
    isolator.PrepareFor(id);
    watch.Stop();
    var own = dir == "" ? [] : new Game([dir], path => path).Paths().ToHashSet();
    var name = dir == "" ? "" : new Game([dir], path => path).Name(0);
    var missing = own.Count(path => !all.Sources(path).Split(',').Contains(name));
    Check(missing == 0, $"{id}: keeps all {own.Count} of its own files ({watch.ElapsedMilliseconds} ms)");
    // Text files are left alone on purpose, and the game reads none of these as content.
    var foreign = all.Paths("BlueprintAsset", "Sprite").Where(path => all.Sources(path) != name).ToList();
    var unlockList = foreign.Where(path => path.StartsWith("factions/faction.") || path.StartsWith("sprites/avatars/")).ToList();
    Check(foreign.Count == unlockList.Count, $"{id}: of other factions, only {unlockList.Count} files for the unlock list remain");
    foreach (var path in foreign.Except(unlockList)) { Console.WriteLine("        " + path + "  from " + all.Sources(path)); }
  }
}
Console.WriteLine(failures == 0 ? "All passed" : failures + " failed");
return failures;

static string Root([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

/// <summary>The game's own asset loader and file lists, filled from mod folders without starting the game.</summary>
class Game {
  const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
  readonly List<IDictionary> _lists = new();
  readonly List<string> _kinds = new();
  readonly ModRepository _repository;
  public AssetLoader Loader { get; }

  public Game(string[] names, Func<string, string> folder) {
    var reader = new SerializedObjectReaderWriter(new JsonMerger());
    var manifests = new ManifestLoader(reader);
    var loaded = names.Select(name => {
      var directory = new DirectoryInfo(folder(name));
      if (!manifests.TryLoadManifest(directory.FullName, out var manifest)) { throw new Exception("No manifest in " + directory); }
      var mod = (Mod)RuntimeHelpers.GetUninitializedObject(typeof(Mod));
      object modDirectory = default(ModDirectory);
      Set(modDirectory, "Directory", directory);
      Set(mod, "ModDirectory", modDirectory); Set(mod, "Manifest", manifest); Set(mod, "IsEnabled", true);
      return mod;
    }).ToImmutableArray();
    typeof(ModdedState).GetProperty("HasUnofficialMods")!.SetValue(null, true);
    _repository = (ModRepository)RuntimeHelpers.GetUninitializedObject(typeof(ModRepository));
    Set(_repository, "Mods", loaded);

    var assembly = Assembly.Load("Timberborn.ModdingAssets");
    var providers = new List<IAssetProvider>();
    foreach (var (asset, converter) in new[] {
        (typeof(Timberborn.BlueprintSystem.BlueprintAsset), "ModBlueprintConverter"),
        (typeof(UnityEngine.Sprite), "ModSpriteConverter"), (typeof(UnityEngine.TextAsset), "ModTextAssetConverter") }) {
      var type = assembly.GetType("Timberborn.ModdingAssets.ModSystemFileProvider`1")!.MakeGenericType(asset);
      var convert = RuntimeHelpers.GetUninitializedObject(assembly.GetType("Timberborn.ModdingAssets." + converter)!);
      var provider = type.GetConstructors(Any)[0].Invoke([_repository, reader, convert]);
      type.GetMethod("Load")!.Invoke(provider, null);
      _lists.Add((IDictionary)type.GetField("_filePaths", Any)!.GetValue(provider)!);
      _kinds.Add(asset.Name);
      providers.Add((IAssetProvider)provider);
    }
    Loader = new AssetLoader(providers);
  }

  public string Name(int order) => _repository.Mods[order].DisplayName;
  public IEnumerable<string> Paths(params string[] kinds) => _lists
      .Where((_, i) => kinds.Length == 0 || kinds.Contains(_kinds[i])).SelectMany(list => list.Keys.Cast<string>());
  public string Sources(string path) => string.Join(",", _lists.Where(list => list.Contains(path))
      .SelectMany(list => ((IList)list[path]!).Cast<object>()).Select(item => item.GetType().GetProperty("Source")!.GetValue(item)));
  public string Everything() => string.Join("\n", Paths().Select(path => path + "=" + Sources(path)));

  static void Set(object target, string property, object value) =>
      target.GetType().GetField($"<{property}>k__BackingField", Any)!.SetValue(target, value);
}

namespace FactionsTogether {
  static class Log {
    public static void Info(string message) => Console.WriteLine("      " + message);
  }
}
