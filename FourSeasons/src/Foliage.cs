using FourSeasons.Core;
using System.Collections.Generic;
using Timberborn.BaseComponentSystem;
using Timberborn.EntitySystem;
using Timberborn.NaturalResourcesModelSystem;
using Timberborn.SingletonSystem;
using Timberborn.TemplateSystem;
using UnityEngine;

namespace FourSeasons {
  /// <summary>Hands the first plant of each kind to <see cref="FoliageColorer"/>.</summary>
  public class SeasonalFoliage : BaseComponent, IPostInitializableEntity {
    private readonly FoliageColorer _colorer;

    public SeasonalFoliage(FoliageColorer colorer) => _colorer = colorer;

    public void PostInitializeEntity() =>
        _colorer.Register(GetComponent<TemplateSpec>().TemplateName, GetComponent<NaturalResourceModel>().GameObject);
  }

  /// <summary>
  /// Leaf textures are gray and get their green from vertex colors, while bark is white there.
  /// All plants of a kind share their meshes, so recoloring the green vertices of a few
  /// dozen meshes recolors the whole map.
  /// </summary>
  public class FoliageColorer : IUpdatableSingleton, IUnloadableSingleton {
    // Dark-looking numbers, because daylight brightens them by about half. Green leaves are around 0.3.
    private static readonly Dictionary<string, Color> AutumnColors = new() {
        { "Birch", new Color(0.50f, 0.37f, 0.10f) },
        { "Oak", new Color(0.38f, 0.20f, 0.09f) },
        { "Maple", new Color(0.46f, 0.15f, 0.07f) },
        { "ChestnutTree", new Color(0.46f, 0.27f, 0.08f) },
        { "BlueberryBush", new Color(0.38f, 0.13f, 0.10f) },
    };
    private static readonly Color SnowColor = new(SeasonLight.LeafSnowRed, SeasonLight.LeafSnowGreen, SeasonLight.LeafSnowBlue);
    private const float SnowCover = 0.8f;
    private const int Steps = 32;

    private readonly SeasonService _seasons;
    private readonly HashSet<string> _seen = new();
    private readonly Dictionary<Mesh, LeafMesh> _meshes = new();
    private (int autumn, int snow) _applied;

    public FoliageColorer(SeasonService seasons) => _seasons = seasons;

    public void Register(string templateName, GameObject plant) {
      if (!_seasons.Config.SeasonalVisuals || !_seen.Add(templateName)) return;
      foreach (var filter in plant.GetComponentsInChildren<MeshFilter>(true)) {
        var mesh = filter.sharedMesh;
        if (mesh && mesh.isReadable && !_meshes.ContainsKey(mesh) && LeafMesh.TryCreate(mesh, templateName) is { } leaves) {
          _meshes.Add(mesh, leaves);
          leaves.Apply(_applied.autumn / (float) Steps, _applied.snow / (float) Steps);
        }
      }
    }

    public void UpdateSingleton() {
      if (!_seasons.Config.SeasonalVisuals) return;
      var target = (Mathf.RoundToInt(_seasons.AutumnColor * Steps), Mathf.RoundToInt(_seasons.Snow * Steps));
      if (target == _applied) return;
      _applied = target;
      foreach (var leaves in _meshes.Values) leaves.Apply(_applied.autumn / (float) Steps, _applied.snow / (float) Steps);
    }

    public void Unload() {
      foreach (var leaves in _meshes.Values) leaves.Restore();
      _meshes.Clear();
    }

    private sealed class LeafMesh {
      private readonly Mesh _mesh;
      private readonly Color32[] _original;
      private readonly Color32[] _current;
      private readonly List<int> _leaves;
      private readonly Color? _autumn;
      private readonly float _averageBrightness;

      private LeafMesh(Mesh mesh, Color32[] colors, List<int> leaves, Color? autumn) {
        _mesh = mesh;
        _original = colors;
        _current = (Color32[]) colors.Clone();
        _leaves = leaves;
        _autumn = autumn;
        foreach (var i in leaves) _averageBrightness += ((Color) colors[i]).grayscale / leaves.Count;
      }

      public static LeafMesh TryCreate(Mesh mesh, string templateName) {
        var colors = mesh.colors32;
        var leaves = new List<int>();
        for (var i = 0; i < colors.Length; i++) {
          if (LeafRule.IsLeaf(colors[i].r, colors[i].g, colors[i].b)) leaves.Add(i);
        }
        if (leaves.Count == 0) return null;
        return new LeafMesh(mesh, colors, leaves, AutumnColors.TryGetValue(templateName, out var c) ? c : null);
      }

      public void Apply(float autumn, float snow) {
        foreach (var i in _leaves) {
          var original = (Color) _original[i];
          var color = original;
          if (_autumn is { } target) {
            // Keep the light and dark leaves that give the crown its shape.
            var shade = Mathf.Clamp(original.grayscale / _averageBrightness, 0.7f, 1.3f);
            color = Color.Lerp(color, target * shade, autumn);
          }
          color = Color.Lerp(color, SnowColor, snow * SnowCover);
          color.a = original.a;
          _current[i] = color;
        }
        if (_mesh) _mesh.colors32 = _current;
      }

      public void Restore() {
        if (_mesh) _mesh.colors32 = _original;
      }
    }
  }
}
