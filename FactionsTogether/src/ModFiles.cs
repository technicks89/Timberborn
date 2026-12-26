using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Timberborn.AssetSystem;
using Timberborn.Modding;

namespace FactionsTogether {
  /// <summary>
  /// The game's own lists of files that mods provide. Each asset path maps to the files that provide it,
  /// and each file carries its mod's position in the load order.
  /// </summary>
  internal sealed class ModFiles {
    private static readonly FieldInfo Providers = AccessTools.Field(typeof(AssetLoader), "_assetProviders");

    private readonly List<Listing> _listings = new();

    public ModRepository Mods { get; }

    public ModFiles(AssetLoader assetLoader) {
      foreach (var provider in (ImmutableArray<IAssetProvider>)Providers.GetValue(assetLoader)) {
        var type = provider.GetType();
        if (AccessTools.Field(type, "_filePaths") is { } files) {
          // Texts stay: translations are loaded once for the whole session, not per settlement.
          var kind = type.BaseType is { IsGenericType: true } ? type.BaseType : type;
          if (kind.GetGenericArguments().FirstOrDefault() != typeof(UnityEngine.TextAsset)) {
            _listings.Add(new Listing((IDictionary)files.GetValue(provider), refilledByGame: false));
          }
          Mods ??= (ModRepository)AccessTools.Field(type, "_modRepository").GetValue(provider);
        } else if (AccessTools.Field(type, "_assetPaths") is { } bundled) {
          _listings.Add(new Listing((IDictionary)bundled.GetValue(provider), refilledByGame: true));
        }
      }
      if (Mods == null) {
        throw new InvalidOperationException("The game no longer lists mod files the way this mod expects.");
      }
    }

    /// <summary>Every blueprint file on disk, with the asset path the game knows it by.</summary>
    public IEnumerable<(int order, string path, FileInfo file)> Blueprints() {
      foreach (var listing in _listings) {
        foreach (var (path, item) in listing.All()) {
          if (Member(item, "File") is FileInfo file && file.Name.EndsWith(".blueprint.json")) {
            yield return (Order(item), path, file);
          }
        }
      }
    }

    public void RestoreAll() => Hide((_, _) => false);

    /// <summary>Hides the chosen files, and brings back everything hidden before. Returns how many.</summary>
    public int Hide(Func<int, string, bool> hidden) => _listings.Sum(listing => listing.Hide(hidden));

    private static int Order(object item) => (int)Member(item, "Order");

    private static readonly Dictionary<(Type, string), FieldInfo> Fields = new();

    private static object Member(object item, string name) {
      var key = (item.GetType(), name);
      if (!Fields.TryGetValue(key, out var field)) {
        field = AccessTools.Field(key.Item1, "_" + name.ToLowerInvariant())
                ?? AccessTools.Field(key.Item1, "<" + name + ">k__BackingField");
        Fields[key] = field;
      }
      return field?.GetValue(item);
    }

    private sealed class Listing {
      private readonly IDictionary _paths;
      // The game refills the asset bundle list before each scene. The others are filled once per session.
      private readonly bool _refilledByGame;
      private List<(string path, IList files)> _full;

      public Listing(IDictionary paths, bool refilledByGame) {
        _paths = paths;
        _refilledByGame = refilledByGame;
      }

      public IEnumerable<(string path, object item)> All() =>
          Full().SelectMany(entry => entry.files.Cast<object>().Select(item => (entry.path, item)));

      public int Hide(Func<int, string, bool> hidden) {
        var full = _refilledByGame ? Snapshot() : Full();
        var count = 0;
        // Rebuilt from scratch so the order never depends on what was hidden earlier.
        _paths.Clear();
        foreach (var (path, files) in full) {
          var kept = files;
          if (files.Cast<object>().Any(item => hidden(Order(item), path))) {
            kept = (IList)Activator.CreateInstance(files.GetType());
            foreach (var item in files) {
              if (hidden(Order(item), path)) {
                count++;
              } else {
                kept.Add(item);
              }
            }
          }
          if (kept.Count > 0) {
            _paths.Add(path, kept);
          }
        }
        return count;
      }

      private List<(string path, IList files)> Full() => _full ??= Snapshot();

      private List<(string path, IList files)> Snapshot() {
        var snapshot = new List<(string, IList)>(_paths.Count);
        foreach (DictionaryEntry entry in _paths) {
          snapshot.Add(((string)entry.Key, (IList)entry.Value));
        }
        return snapshot;
      }
    }
  }
}
