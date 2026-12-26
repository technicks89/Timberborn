using System;
using FactionsTogether.Core;
using HarmonyLib;
using Timberborn.AssetSystem;
using Timberborn.Debugging;
using Timberborn.ExperimentalModeSystem;
using Timberborn.FileSystem;
using Timberborn.GameSaveRepositorySystem;
using Timberborn.GameSceneLoading;
using Timberborn.SceneLoading;

namespace FactionsTogether {
  // The class is internal to the game, so it can only be named, not referenced.
  [HarmonyPatch("Timberborn.SceneLoading.SceneLoader", "LoadSceneInternal")]
  internal static class RememberSceneLoader {
    public static ISceneLoader Current { get; private set; }

    private static void Prefix(ISceneLoader __instance) => Current = __instance;
  }

  [HarmonyPatch(typeof(GameSaveRepository), MethodType.Constructor,
                typeof(IFileService), typeof(FilenameValidator), typeof(ExperimentalMode), typeof(DevModeManager))]
  internal static class RememberSaves {
    public static GameSaveRepository Current { get; private set; }

    private static void Postfix(GameSaveRepository __instance) => Current = __instance;
  }

  /// <summary>The game resets its assets once, right before each scene, when the destination is known.</summary>
  [HarmonyPatch(typeof(AssetLoader), nameof(AssetLoader.Reset))]
  internal static class PrepareFilesForScene {
    private static FactionIsolator _isolator;

    private static void Postfix(AssetLoader __instance) {
      try {
        _isolator ??= new FactionIsolator(new ModFiles(__instance), ModStarter.Settings);
        if (FactionAboutToBePlayed() is { } faction) {
          _isolator.PrepareFor(faction);
        } else {
          _isolator.ShowEverything();
        }
      } catch (Exception e) {
        Log.Error("Could not set faction mods aside, so all of them stay active", e);
        TryShowEverything();
      }
    }

    private static string FactionAboutToBePlayed() {
      if (RememberSceneLoader.Current == null
          || !RememberSceneLoader.Current.TryGetSceneParameters<GameSceneParameters>(out var game)) {
        return null;
      }
      if (game.NewGame) {
        return game.NewGameConfiguration.FactionId;
      }
      using var save = RememberSaves.Current.OpenSaveWithoutLogging(game.SaveReference);
      return SaveFaction.Read(save)
             ?? throw new InvalidOperationException("The save does not say which faction it belongs to.");
    }

    private static void TryShowEverything() {
      try {
        _isolator?.ShowEverything();
      } catch (Exception e) {
        Log.Error("Could not bring all mod files back", e);
      }
    }
  }
}
