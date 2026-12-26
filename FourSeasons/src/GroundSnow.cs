using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FourSeasons.Core;
using Timberborn.SingletonSystem;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FourSeasons {
  /// <summary>
  /// Covers the ground by swapping the terrain textures for snowed-over copies. Blending runs
  /// on a worker thread, one texture at a time, and only while the snow level is changing.
  /// </summary>
  public class GroundSnow : ILateUpdatableSingleton, IUnloadableSingleton {
    private const int Steps = 10;
    private const int NoiseSize = 512;
    private static readonly int BaseAlbedo = Shader.PropertyToID("_BaseAlbedoTex");
    private static readonly Color32 Snow =
        new(SeasonLight.GroundSnowRed, SeasonLight.GroundSnowGreen, SeasonLight.GroundSnowBlue, 255);
    // Terrain is shaded by a gradient over altitude. Flattening it keeps snow the same color everywhere.
    private static readonly Color32 SnowAltitudeShade =
        new(SeasonLight.NeutralShade, SeasonLight.NeutralShade, SeasonLight.NeutralShade, 255);

    private readonly SeasonService _seasons;
    private List<Layer> _layers;
    private float[] _noise;
    private int _target;
    private int _next;
    private Task<Color32[]> _blending;
    private Layer _blendingLayer;
    private bool _failed;

    public GroundSnow(SeasonService seasons) => _seasons = seasons;

    public void LateUpdateSingleton() {
      if (_failed || !_seasons.Config.SeasonalVisuals) return;
      try {
        Advance();
      } catch (Exception e) {
        // Snow is decoration. Never let it take the game down.
        _failed = true;
        Debug.LogError("[FourSeasons] Ground snow turned off after an error: " + e);
        RestoreAll();
      }
    }

    public void Unload() => RestoreAll();

    private void Advance() {
      if (_blending != null) {
        if (!_blending.IsCompleted) return;
        _blendingLayer.Show(_blending.GetAwaiter().GetResult());
        _blending = null;
        return;
      }
      var level = Mathf.RoundToInt(_seasons.Snow * Steps);
      if (level != _target) {
        _target = level;
        _next = 0;
        if (level == 0) RestoreAll();
      }
      if (_target == 0) return;
      _layers ??= FindLayers();
      _noise ??= SnowBlend.TileableNoise(NoiseSize, 8, 1234);
      if (_next >= _layers.Count) return;
      _blendingLayer = _layers[_next++];
      var layer = _blendingLayer;
      var amount = _target / (float) Steps;
      layer.Capture();
      _blending = Task.Run(() => layer.Blend(amount, _noise));
    }

    private static List<Layer> FindLayers() {
      var layers = new List<Layer>();
      var grass = new List<Material>();
      Texture grassTexture = null;
      foreach (var material in Resources.FindObjectsOfTypeAll<Material>()) {
        if (!material.HasProperty(BaseAlbedo)) continue;
        var texture = material.GetTexture(BaseAlbedo);
        if (!texture || texture.name != "Grass") continue;
        grassTexture = texture;
        grass.Add(material);
      }
      if (grassTexture) {
        layers.Add(new Layer(grassTexture, 2048, Snow, true, t => {
          foreach (var material in grass) if (material) material.SetTexture(BaseAlbedo, t);
        }));
      } else {
        Debug.LogWarning("[FourSeasons] Grass texture not found, so grass will stay green in winter.");
      }
      AddGlobal(layers, "_DesertTex", 2048, Snow, true);
      AddGlobal(layers, "_WetFieldTex", 1024, Snow, true);
      AddGlobal(layers, "_DryFieldTex", 1024, Snow, true);
      AddGlobal(layers, "_AltitudeMultiplierTex", 2048, SnowAltitudeShade, false);
      AddGlobal(layers, "_DesertAltitudeMultiplierTex", 2048, SnowAltitudeShade, false);
      return layers;
    }

    private static void AddGlobal(List<Layer> layers, string name, int maxSize, Color32 snow, bool patchy) {
      var id = Shader.PropertyToID(name);
      var texture = Shader.GetGlobalTexture(id);
      if (texture) layers.Add(new Layer(texture, maxSize, snow, patchy, t => Shader.SetGlobalTexture(id, t)));
      else Debug.LogWarning("[FourSeasons] Terrain texture " + name + " not found.");
    }

    private void RestoreAll() {
      _blending = null;
      if (_layers == null) return;
      foreach (var layer in _layers) layer.Restore();
      _layers = null;
    }

    private sealed class Layer {
      private readonly Texture _original;
      private readonly int _width, _height;
      private readonly Color32 _snow;
      private readonly bool _patchy;
      private readonly Action<Texture> _assign;
      private Color32[] _pixels;
      private Texture2D _snowy;

      public Layer(Texture original, int maxSize, Color32 snow, bool patchy, Action<Texture> assign) {
        _original = original;
        _width = Math.Min(original.width, maxSize);
        _height = Math.Min(original.height, maxSize);
        _snow = snow;
        _patchy = patchy;
        _assign = assign;
      }

      /// <summary>The game's textures cannot be read directly, so go through the graphics card.</summary>
      public void Capture() {
        if (_pixels != null) return;
        _snowy = new Texture2D(_width, _height, TextureFormat.RGBA32, _patchy, false) {
            name = _original.name + " (snow)",
            wrapMode = _original.wrapMode,
            filterMode = _original.filterMode,
            anisoLevel = _original.anisoLevel
        };
        var target = RenderTexture.GetTemporary(_width, _height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        try {
          Graphics.Blit(_original, target);
          RenderTexture.active = target;
          _snowy.ReadPixels(new Rect(0, 0, _width, _height), 0, 0, false);
          _pixels = _snowy.GetPixels32();
        } finally {
          RenderTexture.active = previous;
          RenderTexture.ReleaseTemporary(target);
        }
      }

      // Runs off the main thread: no Unity calls here.
      public Color32[] Blend(float level, float[] noise) {
        var result = new Color32[_pixels.Length];
        for (var y = 0; y < _height; y++) {
          var noiseRow = y * NoiseSize / _height * NoiseSize;
          for (var x = 0; x < _width; x++) {
            var i = y * _width + x;
            var cover = _patchy ? SnowBlend.Coverage(level, noise[noiseRow + x * NoiseSize / _width]) * 0.94f : level;
            var p = _pixels[i];
            result[i] = new Color32((byte) (p.r + (_snow.r - p.r) * cover), (byte) (p.g + (_snow.g - p.g) * cover),
                (byte) (p.b + (_snow.b - p.b) * cover), p.a);
          }
        }
        return result;
      }

      public void Show(Color32[] pixels) {
        _snowy.SetPixels32(pixels);
        _snowy.Apply(_patchy);
        _assign(_snowy);
      }

      public void Restore() {
        _assign(_original);
        if (_snowy) Object.Destroy(_snowy);
        _snowy = null;
      }
    }
  }
}
