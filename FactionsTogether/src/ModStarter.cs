using System;
using System.IO;
using FactionsTogether.Core;
using HarmonyLib;
using Timberborn.ModManagerScene;
using UnityEngine;

namespace FactionsTogether {
  public class ModStarter : IModStarter {
    internal static Settings Settings { get; private set; } = new();

    public void StartMod(IModEnvironment modEnvironment) {
      try {
        Settings = Settings.Parse(File.ReadAllText(Path.Combine(modEnvironment.ModPath, "settings.json")));
      } catch (Exception e) {
        Log.Error("Could not read settings.json, so the defaults apply", e);
      }
      new Harmony("FactionsTogether").PatchAll(typeof(ModStarter).Assembly);
    }
  }

  internal static class Log {
    public static void Info(string message) => Debug.Log("[Factions Together] " + message);

    public static void Error(string message, Exception e) =>
        Debug.LogWarning("[Factions Together] " + message + ": " + e);
  }
}
