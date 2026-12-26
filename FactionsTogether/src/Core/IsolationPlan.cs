using System;
using System.Collections.Generic;
using System.Linq;

namespace FactionsTogether.Core {
  /// <summary>One enabled mod, as far as deciding what to set aside is concerned.</summary>
  public sealed class ModFacts {
    public int Order;
    public string Id = "";
    public IReadOnlyCollection<string> Requires = Array.Empty<string>();
    /// <summary>Ids of the factions this mod adds. Empty for every other kind of mod.</summary>
    public IReadOnlyCollection<string> Factions = Array.Empty<string>();
  }

  /// <summary>Decides which mods a settlement of one faction has to do without.</summary>
  public static class IsolationPlan {
    public static HashSet<int> ModsToSetAside(IReadOnlyCollection<ModFacts> mods, string faction,
                                              IReadOnlyCollection<string> never) {
      var byId = mods.ToLookup(mod => mod.Id, StringComparer.OrdinalIgnoreCase);
      // Whatever the played faction is built on stays, even if that is another faction mod.
      var needed = new HashSet<ModFacts>();
      foreach (var mod in mods.Where(mod => mod.Factions.Contains(faction))) {
        needed.Add(mod);
        needed.UnionWith(RequiredBy(mod, byId));
      }

      bool Stays(ModFacts mod) =>
          needed.Contains(mod) || never.Contains(mod.Id, StringComparer.OrdinalIgnoreCase);

      var unusedFactions = mods.Where(mod => mod.Factions.Count > 0 && !Stays(mod)).ToHashSet();
      var aside = new HashSet<int>(unusedFactions.Select(mod => mod.Order));
      foreach (var mod in mods.Where(mod => mod.Factions.Count == 0 && !Stays(mod))) {
        // An add-on goes with its faction, unless it also serves a faction mod that stays.
        var factionMods = RequiredBy(mod, byId).Where(other => other.Factions.Count > 0).ToList();
        if (factionMods.Count > 0 && factionMods.All(unusedFactions.Contains)) {
          aside.Add(mod.Order);
        }
      }
      return aside;
    }

    private static HashSet<ModFacts> RequiredBy(ModFacts mod, ILookup<string, ModFacts> byId) {
      var found = new HashSet<ModFacts>();
      var queue = new Queue<ModFacts>();
      queue.Enqueue(mod);
      while (queue.Count > 0) {
        foreach (var other in queue.Dequeue().Requires.SelectMany(id => byId[id])) {
          if (other != mod && found.Add(other)) {
            queue.Enqueue(other);
          }
        }
      }
      return found;
    }
  }
}
