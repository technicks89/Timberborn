using System;
using System.Collections.Generic;
using System.Linq;
using FourSeasons.Core;
using HarmonyLib;
using Timberborn.GameCycleSystem;
using Timberborn.Gathering;
using Timberborn.Growing;
using Timberborn.HazardousWeatherSystem;
using Timberborn.MapStateSystem;
using Timberborn.ModManagerScene;
using Timberborn.SkySystem;
using Timberborn.TimeSystem;
using Timberborn.WeatherSystem;
using UnityEngine;

namespace FourSeasons {
  public class ModStarter : IModStarter {
    public void StartMod(IModEnvironment modEnvironment) => new Harmony("FourSeasons").PatchAll(typeof(ModStarter).Assembly);
  }

  /// <summary>Trees, crops and bushes grow on the seasonal clock.</summary>
  [HarmonyPatch(typeof(Growable), MethodType.Constructor, typeof(ITimeTriggerFactory))]
  internal static class GrowablePatch {
    private static void Prefix(ref ITimeTriggerFactory timeTriggerFactory) =>
        timeTriggerFactory = SeasonService.Active ?? timeTriggerFactory;
  }

  /// <summary>So does the regrowth of berries, syrup and other gathered goods.</summary>
  [HarmonyPatch(typeof(GatherableYieldGrower), MethodType.Constructor, typeof(ITimeTriggerFactory), typeof(MapEditorMode))]
  internal static class GatherableYieldGrowerPatch {
    private static void Prefix(ref ITimeTriggerFactory timeTriggerFactory) =>
        timeTriggerFactory = SeasonService.Active ?? timeTriggerFactory;
  }

  /// <summary>Rolls the mild weather first, so its length is known when the hazard is rolled.</summary>
  [HarmonyPatch(typeof(GameCycleService), MethodType.Constructor, typeof(Timberborn.SingletonSystem.EventBus),
      typeof(Timberborn.WorldPersistence.ISingletonLoader), typeof(IDayNightCycle), typeof(MapEditorMode),
      typeof(IEnumerable<ICycleDuration>))]
  internal static class CycleOrderPatch {
    private static void Prefix(ref IEnumerable<ICycleDuration> cycleDurations) =>
        cycleDurations = cycleDurations.OrderBy(d => d is TemperateWeatherDurationService ? 0 : 1).ToArray();
  }

  [HarmonyPatch(typeof(DroughtWeather), nameof(DroughtWeather.GetDurationAtCycle))]
  internal static class DroughtLengthPatch {
    private static void Postfix(ref int __result) {
      if (SeasonService.Active is { } seasons)
        __result = HazardLength.Scale(__result, seasons.EffectsWhenHazardStarts.DroughtLength);
    }
  }

  [HarmonyPatch(typeof(BadtideWeather), nameof(BadtideWeather.GetDurationAtCycle))]
  internal static class BadtideLengthPatch {
    private static void Postfix(ref int __result) {
      if (SeasonService.Active is { } seasons)
        __result = HazardLength.Scale(__result, seasons.EffectsWhenHazardStarts.BadtideLength);
    }
  }

  internal static class HazardLength {
    // Zero means hazards are off in the game's difficulty settings, which must stay that way.
    public static int Scale(int days, float multiplier) =>
        days <= 0 ? days : Math.Max(1, (int) Math.Round(days * multiplier, MidpointRounding.AwayFromZero));
  }

  [HarmonyPatch(typeof(HazardousWeatherRandomizer), "GetBadtideChance")]
  internal static class BadtideChancePatch {
    private static void Postfix(ref float __result) {
      // 0 and 1 are the game forbidding or forcing a badtide, for example to end a streak.
      if (__result > 0f && __result < 1f && SeasonService.Active is { } seasons)
        __result = Mathf.Clamp01(__result * seasons.EffectsWhenHazardStarts.BadtideChance);
    }
  }

  [HarmonyPatch(typeof(Sun), "UpdateColors")]
  internal static class SunPatch {
    private static readonly float[] Red = { 1f, 1f, 1f, 0.88f };
    private static readonly float[] Green = { 1f, 0.98f, 0.96f, 0.90f };
    private static readonly float[] Blue = { 1f, 0.92f, 0.9f, 0.92f };
    private static readonly float[] Intensity = { 1f, 1.06f, 0.97f, 0.88f };
    private static readonly float[] Softening = { 0f, 0f, 0.4f, 0.8f };
    private static readonly float[] FogDensity = { 1f, 0.9f, 1.25f, 1.5f };

    private static void Postfix(Light ____sun) {
      if (SeasonService.Active is not { } seasons || !seasons.Config.SeasonalVisuals) return;
      var tint = new Color(seasons.Blend(Red), seasons.Blend(Green), seasons.Blend(Blue));
      var softening = seasons.Blend(Softening);
      ____sun.color = Soften(____sun.color, softening) * tint;
      ____sun.intensity *= seasons.Blend(Intensity);
      RenderSettings.ambientSkyColor = Soften(RenderSettings.ambientSkyColor, softening);
      RenderSettings.ambientEquatorColor = Soften(RenderSettings.ambientEquatorColor, softening) * tint;
      RenderSettings.ambientGroundColor = Soften(RenderSettings.ambientGroundColor, softening);
      RenderSettings.fogColor *= tint;
      RenderSettings.fogDensity *= seasons.Blend(FogDensity);
    }

    private static Color Soften(Color c, float strength) {
      var (r, g, b) = SeasonLight.Soften(c.r, c.g, c.b, strength);
      return new Color(r, g, b, c.a);
    }
  }
}
