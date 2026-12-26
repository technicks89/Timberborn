using System;

namespace FourSeasons.Core {
  /// <summary>
  /// Colors for snow and for the light that falls on it. The game does its color math in gamma space and
  /// blooms anything lit well past 1, so snow has to start out as a mid gray to end up looking white.
  /// </summary>
  public static class SeasonLight {
    public const byte GroundSnowRed = 145, GroundSnowGreen = 143, GroundSnowBlue = 134;
    /// <summary>The terrain shader doubles its altitude texture, so this value leaves the snow as it is.</summary>
    public const byte NeutralShade = 128;
    public const float LeafSnowRed = 0.54f, LeafSnowGreen = 0.54f, LeafSnowBlue = 0.51f;

    /// <summary>
    /// Pulls strongly colored light toward gray. Grass hides the game's red sunsets and blue nights,
    /// but snow takes on their full color. Nearly white light is left almost alone.
    /// </summary>
    public static (float r, float g, float b) Soften(float r, float g, float b, float strength) {
      var max = Math.Max(r, Math.Max(g, b));
      if (max <= 0f) return (r, g, b);
      var middle = Math.Max(Math.Min(r, g), Math.Min(Math.Max(r, g), b));
      var cast = Math.Min(1f, (max - middle) / max * 4f);
      // Blue is how the game shows night and shade, so more of it stays.
      var t = strength * cast * (b == max ? 0.5f : 1f);
      var gray = 0.299f * r + 0.587f * g + 0.114f * b;
      return (r + (gray - r) * t, g + (gray - g) * t, b + (gray - b) * t);
    }
  }
}
