namespace FourSeasons {
  public static class LeafRule {
    /// <summary>True for healthy green. Bark, fruit and the brown of drying plants are left alone.</summary>
    public static bool IsLeaf(byte r, byte g, byte b) => g > r && g > b && (g - b) * 5 > g;
  }
}
