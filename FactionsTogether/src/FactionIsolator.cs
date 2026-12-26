using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FactionsTogether.Core;
using Timberborn.Modding;

namespace FactionsTogether {
  /// <summary>Sets aside the files of faction mods that the settlement being loaded does not use.</summary>
  internal sealed class FactionIsolator {
    private static readonly string[] BaseFactions = { "Folktails", "IronTeeth" };

    private readonly ModFiles _files;
    private readonly Settings _settings;
    private readonly List<ModFacts> _mods = new();
    // Files that define a faction. They stay, so that other factions can still be unlocked while playing.
    private readonly HashSet<(int order, string path)> _factionFiles = new();
    private readonly Dictionary<int, HashSet<string>> _keptPaths = new();

    public FactionIsolator(ModFiles files, Settings settings) {
      _files = files;
      _settings = settings;
      ReadMods();
    }

    public void ShowEverything() => _files.RestoreAll();

    public void PrepareFor(string faction) {
      var mixer = _mods.FirstOrDefault(
          mod => _settings.DoNothingWhenEnabled.Contains(mod.Id, StringComparer.OrdinalIgnoreCase));
      if (mixer != null) {
        _files.RestoreAll();
        Log.Info($"{mixer.Id} needs every faction present, so nothing is set aside.");
        return;
      }
      var aside = IsolationPlan.ModsToSetAside(_mods, faction, _settings.NeverSetAside);
      foreach (var order in aside.Where(order => !_keptPaths.ContainsKey(order))) {
        _keptPaths[order] = PathsToKeep(order);
      }
      var count = _files.Hide((order, path) => aside.Contains(order) && !_keptPaths[order].Contains(path));
      Log.Info(aside.Count == 0
          ? $"Playing {faction}. No faction mods to set aside."
          : $"Playing {faction}. Set aside {count} files of: "
            + string.Join(", ", _mods.Where(mod => aside.Contains(mod.Order)).Select(mod => mod.Id)));
    }

    private void ReadMods() {
      var factions = new Dictionary<int, HashSet<string>>();
      foreach (var (order, path, file) in _files.Blueprints()) {
        // An optional blueprint only adjusts a faction that some other mod defines.
        if (path.EndsWith(".optional.blueprint")
            || BlueprintFacts.FactionId(File.ReadAllText(file.FullName)) is not { } faction
            || BaseFactions.Contains(faction)) {
          continue;
        }
        if (!factions.TryGetValue(order, out var ids)) {
          factions[order] = ids = new HashSet<string>();
        }
        ids.Add(faction);
        _factionFiles.Add((order, path));
      }
      foreach (var mod in _files.Mods.EnabledMods) {
        var order = _files.Mods.Mods.IndexOf(mod);
        _mods.Add(new ModFacts {
            Order = order,
            Id = mod.Manifest.Id,
            Requires = mod.Manifest.RequiredMods.Select(required => required.Id).ToList(),
            Factions = factions.TryGetValue(order, out var ids) ? ids : Array.Empty<string>()
        });
      }
    }

    private HashSet<string> PathsToKeep(int order) {
      var kept = new HashSet<string>();
      var ownSpecs = SpecsInCodeOf(_files.Mods.Mods[order]);
      foreach (var (fileOrder, path, file) in _files.Blueprints().Where(blueprint => blueprint.order == order)) {
        if (_factionFiles.Contains((fileOrder, path))) {
          kept.Add(path);
          // Its portraits and logo are shown in the list of factions left to unlock.
          kept.UnionWith(BlueprintFacts.PossibleAssetPaths(File.ReadAllText(file.FullName))
                             .Where(asset => !asset.EndsWith(".blueprint")));
        } else if (ownSpecs.Count > 0
                   && BlueprintFacts.SpecNames(File.ReadAllText(file.FullName)).Any(ownSpecs.Contains)) {
          // A mod's code keeps running, and may insist on finding its own settings.
          kept.Add(path);
        }
      }
      return kept;
    }

    private static HashSet<string> SpecsInCodeOf(Mod mod) {
      var specs = new HashSet<string>();
      // The game loads mod code from memory, so assemblies can only be matched by name.
      var names = mod.ModDirectory.Directory.GetFiles("*.dll", SearchOption.AllDirectories)
          .Select(file => Path.GetFileNameWithoutExtension(file.Name)).ToHashSet();
      if (names.Count == 0) {
        return specs;
      }
      foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies()) {
        if (names.Contains(assembly.GetName().Name)) {
          specs.UnionWith(TypesIn(assembly).Select(type => type.Name).Where(name => name.EndsWith("Spec")));
        }
      }
      return specs;
    }

    private static IEnumerable<Type> TypesIn(Assembly assembly) {
      try {
        return assembly.GetTypes();
      } catch (ReflectionTypeLoadException e) {
        return e.Types.Where(type => type != null);
      }
    }
  }
}
