using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FactionsTogether.Core {
  /// <summary>What a blueprint file says, read without the game's own deserializer.</summary>
  public static class BlueprintFacts {
    private const string FactionKey = "FactionSpec";

    /// <summary>The id of the faction a blueprint defines, or null.</summary>
    public static string FactionId(string json) {
      // Mods hold thousands of blueprints and only a handful define factions.
      return json.Contains("\"" + FactionKey + "\"") && Parse(json) is { } blueprint
             && blueprint[FactionKey] is JObject faction && faction["Id"] is JValue { Value: string id }
          ? id
          : null;
    }

    public static IEnumerable<string> SpecNames(string json) =>
        Parse(json)?.Properties().Select(property => property.Name) ?? Enumerable.Empty<string>();

    /// <summary>Every text value in the file, in the form the game uses for asset paths.</summary>
    public static IEnumerable<string> PossibleAssetPaths(string json) =>
        Parse(json)?.Descendants().OfType<JValue>().Select(value => value.Value).OfType<string>()
            .Where(text => text.Contains("/")).Select(text => text.Replace('\\', '/').ToLowerInvariant())
        ?? Enumerable.Empty<string>();

    private static JObject Parse(string json) {
      try {
        return JObject.Parse(json);
      } catch (JsonException) {
        return null;
      }
    }
  }
}
