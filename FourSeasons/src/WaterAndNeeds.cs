using System.Collections.Generic;
using HarmonyLib;
using Timberborn.BaseComponentSystem;
using Timberborn.EntitySystem;
using Timberborn.NeedSystem;
using Timberborn.SingletonSystem;
using Timberborn.TemplateSystem;
using Timberborn.TimeSystem;
using Timberborn.WaterSourceSystem;

namespace FourSeasons {
  public class SeasonalRiverFlow : BaseComponent, IInitializableEntity, IWaterStrengthModifier {
    private readonly SeasonService _seasons;

    public SeasonalRiverFlow(SeasonService seasons) => _seasons = seasons;

    public void InitializeEntity() {
      // Snowmelt feeds rivers. It should not make badwater springs worse.
      if (!GetComponent<TemplateSpec>().TemplateName.Contains("Badwater"))
        GetComponent<WaterSource>().AddWaterStrengthModifier(this);
    }

    public float GetStrengthModifier() => _seasons.RiverFlow;
  }

  /// <summary>Changes how fast one beaver gets hungry and thirsty. Bots have neither need.</summary>
  public class SeasonalAppetite : BaseComponent, IInitializableEntity, IDeletableEntity {
    private static readonly AccessTools.FieldRef<NeedManager, Needs> NeedsField =
        AccessTools.FieldRefAccess<NeedManager, Needs>("_needs");
    private static readonly AccessTools.FieldRef<Need, float> DeltaField =
        AccessTools.FieldRefAccess<Need, float>("_deltaPointsPerUpdate");

    private readonly SeasonalAppetites _appetites;
    private Need _hunger, _thirst;
    private float _baseHunger, _baseThirst;

    public SeasonalAppetite(SeasonalAppetites appetites) => _appetites = appetites;

    public void InitializeEntity() {
      var needs = NeedsField(GetComponent<NeedManager>());
      if (needs.TryGetNeed("Hunger", out _hunger)) _baseHunger = DeltaField(_hunger);
      if (needs.TryGetNeed("Thirst", out _thirst)) _baseThirst = DeltaField(_thirst);
      _appetites.Add(this);
    }

    public void DeleteEntity() => _appetites.Remove(this);

    public void Apply(FourSeasonsEffectsSpec effects) {
      if (_hunger != null) DeltaField(_hunger) = _baseHunger * effects.Hunger;
      if (_thirst != null) DeltaField(_thirst) = _baseThirst * effects.Thirst;
    }
  }

  public class SeasonalAppetites : ILoadableSingleton {
    private readonly SeasonService _seasons;
    private readonly EventBus _eventBus;
    private readonly HashSet<SeasonalAppetite> _all = new();

    public SeasonalAppetites(SeasonService seasons, EventBus eventBus) {
      _seasons = seasons;
      _eventBus = eventBus;
    }

    public void Load() => _eventBus.Register(this);

    public void Add(SeasonalAppetite appetite) {
      _all.Add(appetite);
      appetite.Apply(_seasons.CurrentEffects);
    }

    public void Remove(SeasonalAppetite appetite) => _all.Remove(appetite);

    [OnEvent]
    public void OnDaytimeStart(DaytimeStartEvent daytimeStartEvent) {
      foreach (var appetite in _all) appetite.Apply(_seasons.CurrentEffects);
    }
  }
}
