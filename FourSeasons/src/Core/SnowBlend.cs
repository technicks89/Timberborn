using System;

namespace FourSeasons.Core {
  public static class SnowBlend {
    /// <summary>
    /// Share of a texel hidden by snow. Noise makes it settle in patches, yet a level of 0
    /// is always bare and a level of 1 always fully covered.
    /// </summary>
    public static float Coverage(float level, float noise) =>
        Math.Min(1f, Math.Max(0f, level * 2.5f - noise * 1.5f));

    /// <summary>Smooth noise from 0 to 1 that repeats every <paramref name="size"/> texels.</summary>
    public static float[] TileableNoise(int size, int cells, int seed) {
      var random = new Random(seed);
      var result = new float[size * size];
      var total = 0f;
      var weight = 1f;
      for (var octave = 0; octave < 4 && cells <= size; octave++, cells *= 2, weight *= 0.5f) {
        var lattice = new float[cells * cells];
        for (var i = 0; i < lattice.Length; i++) lattice[i] = (float) random.NextDouble();
        for (var y = 0; y < size; y++) {
          var fy = y * cells / (float) size;
          var y0 = (int) fy;
          var ty = Ease(fy - y0);
          var row0 = y0 * cells;
          var row1 = (y0 + 1) % cells * cells;
          for (var x = 0; x < size; x++) {
            var fx = x * cells / (float) size;
            var x0 = (int) fx;
            var tx = Ease(fx - x0);
            var x1 = (x0 + 1) % cells;
            var top = lattice[row0 + x0] + (lattice[row0 + x1] - lattice[row0 + x0]) * tx;
            var bottom = lattice[row1 + x0] + (lattice[row1 + x1] - lattice[row1 + x0]) * tx;
            result[y * size + x] += (top + (bottom - top) * ty) * weight;
          }
        }
        total += weight;
      }
      for (var i = 0; i < result.Length; i++) result[i] /= total;
      return result;
    }

    private static float Ease(float t) => t * t * (3 - 2 * t);
  }
}
