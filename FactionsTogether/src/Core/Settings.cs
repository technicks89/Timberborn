using System;
using Newtonsoft.Json;

namespace FactionsTogether.Core {
  public sealed class Settings {
    /// <summary>Ids of mods that always stay, whichever faction is played.</summary>
    public string[] NeverSetAside = Array.Empty<string>();
    /// <summary>Ids of mods that mix factions on purpose and so need all of them present.</summary>
    public string[] DoNothingWhenEnabled = Array.Empty<string>();

    public static Settings Parse(string json) {
      var settings = JsonConvert.DeserializeObject<Settings>(json) ?? new Settings();
      settings.NeverSetAside ??= Array.Empty<string>();
      settings.DoNothingWhenEnabled ??= Array.Empty<string>();
      return settings;
    }
  }
}
