using FourSeasons.Core;
using Timberborn.BlueprintSystem;

namespace FourSeasons {
  // The game looks specs up by bare type name across all mods, and two with the same name
  // stop it from loading. Keep the prefix.
  public record FourSeasonsConfigSpec : ComponentSpec {
    [Serialize] public int SeasonLengthInDays { get; init; }
    [Serialize] public float TransitionDays { get; init; }
    [Serialize] public bool SeasonalVisuals { get; init; }
    [Serialize] public FourSeasonsEffectsSpec Spring { get; init; }
    [Serialize] public FourSeasonsEffectsSpec Summer { get; init; }
    [Serialize] public FourSeasonsEffectsSpec Autumn { get; init; }
    [Serialize] public FourSeasonsEffectsSpec Winter { get; init; }

    public FourSeasonsEffectsSpec For(Season season) => season switch {
        Season.Spring => Spring,
        Season.Summer => Summer,
        Season.Autumn => Autumn,
        _ => Winter
    };
  }

  public record FourSeasonsEffectsSpec {
    [Serialize] public float PlantGrowth { get; init; }
    [Serialize] public float RiverFlow { get; init; }
    [Serialize] public float Hunger { get; init; }
    [Serialize] public float Thirst { get; init; }
    [Serialize] public float DroughtLength { get; init; }
    [Serialize] public float BadtideLength { get; init; }
    [Serialize] public float BadtideChance { get; init; }
  }
}

namespace System.Runtime.CompilerServices {
  internal static class IsExternalInit { }
}
