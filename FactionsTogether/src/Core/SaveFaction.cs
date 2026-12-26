using System.IO;
using System.IO.Compression;
using Newtonsoft.Json;

namespace FactionsTogether.Core {
  /// <summary>Reads which faction a save belongs to, without loading the rest of the save.</summary>
  public static class SaveFaction {
    private const string WorldEntry = "world.json";
    private const string FactionPath = "Singletons.FactionService.Id";

    public static string Read(Stream save) {
      using var zip = new ZipArchive(save, ZipArchiveMode.Read, leaveOpen: true);
      var entry = zip.GetEntry(WorldEntry);
      if (entry == null) {
        return null;
      }
      using var text = new StreamReader(entry.Open());
      using var json = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None };
      while (json.Read()) {
        if (json.TokenType == JsonToken.String && json.Path == FactionPath) {
          return (string)json.Value;
        }
        // Entities make up most of the file and come after the singletons.
        if (json.TokenType == JsonToken.PropertyName && json.Depth == 1 && (string)json.Value != "Singletons") {
          json.Skip();
        }
      }
      return null;
    }
  }
}
