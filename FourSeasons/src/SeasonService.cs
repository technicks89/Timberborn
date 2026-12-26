using System;
using System.Linq;
using FourSeasons.Core;
using Timberborn.BlueprintSystem;
using Timberborn.SingletonSystem;
using Timberborn.TickSystem;
using Timberborn.TimeSystem;
using Timberborn.WeatherSystem;

namespace FourSeasons {
  public class SeasonService : ILoadableSingleton, IUnloadableSingleton, ITickableSingleton, ITimeTriggerFactory {
    /// <summary>For Harmony patches, which cannot be injected. Null outside a running game.</summary>
    public static SeasonService Active { get; private set; }

    private static readonly Season[] AllSeasons = { Season.Spring, Season.Summer, Season.Autumn, Season.Winter };

    private readonly IDayNightCycle _dayNightCycle;
    private readonly ISpecService _specService;
    private readonly TemperateWeatherDurationService _temperateWeather;

    private FourSeasonsConfigSpec _config;
    private SeasonCalendar _calendar;
    private GrowthTriggerQueue _growth;
    private float[] _riverFlow;

    public SeasonService(IDayNightCycle dayNightCycle, ISpecService specService,
                         TemperateWeatherDurationService temperateWeather) {
      _dayNightCycle = dayNightCycle;
      _specService = specService;
      _temperateWeather = temperateWeather;
      Active = this;
    }

    // The first weather cycle of a new game can be rolled before Load is called here,
    // so everything goes through EnsureLoaded.
    public FourSeasonsConfigSpec Config { get { EnsureLoaded(); return _config; } }
    public SeasonCalendar Calendar { get { EnsureLoaded(); return _calendar; } }

    public Season Current => Calendar.SeasonOf(_dayNightCycle.DayNumber);
    public int DayOfSeason => Calendar.DayOfSeason(_dayNightCycle.DayNumber);
    public FourSeasonsEffectsSpec CurrentEffects => Config.For(Current);

    public float RiverFlow => Calendar.Blend(_dayNightCycle.PartialDayNumber, _riverFlow, _config.TransitionDays);
    public float Snow => Calendar.SnowLevel(_dayNightCycle.PartialDayNumber, _config.TransitionDays);
    public float AutumnColor => Calendar.AutumnLevel(_dayNightCycle.PartialDayNumber, _config.TransitionDays);

    public float Blend(float[] bySeason) =>
        Calendar.Blend(_dayNightCycle.PartialDayNumber, bySeason, _config.TransitionDays);

    /// <summary>
    /// Effects for the hazard being rolled. That happens on the first day of a cycle, so
    /// use the season the hazard will start in rather than today's.
    /// </summary>
    public FourSeasonsEffectsSpec EffectsWhenHazardStarts =>
        Config.For(Calendar.SeasonOf(Math.Max(1, _dayNightCycle.DayNumber) + _temperateWeather.TemperateWeatherDuration));

    public ITimeTrigger Create(Action action, float delayInDays) {
      EnsureLoaded();
      return _growth.Create(action, delayInDays);
    }

    public void Load() => EnsureLoaded();

    public void Tick() => _growth.Tick();

    public void Unload() {
      if (Active == this) Active = null;
    }

    private void EnsureLoaded() {
      if (_config != null) return;
      var config = _specService.GetSingleSpec<FourSeasonsConfigSpec>();
      _calendar = new SeasonCalendar(Math.Max(1, config.SeasonLengthInDays),
          AllSeasons.Select(s => (double) Math.Max(0.01f, config.For(s).PlantGrowth)).ToArray());
      _riverFlow = AllSeasons.Select(s => Math.Max(0f, config.For(s).RiverFlow)).ToArray();
      _growth = new GrowthTriggerQueue(_calendar, () => _dayNightCycle.PartialDayNumber);
      _config = config;
    }
  }
}
