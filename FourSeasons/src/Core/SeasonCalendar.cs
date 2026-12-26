using System;

namespace FourSeasons.Core {
  public enum Season { Spring, Summer, Autumn, Winter }

  /// <summary>
  /// Everything about seasons follows from the day number, so nothing is saved and
  /// multiplayer clients on the same day always agree. Days count from 1, as in the game.
  /// </summary>
  public sealed class SeasonCalendar {
    public const int SeasonCount = 4;
    private readonly double[] _growthRates;
    private readonly double _growthPerYear;

    public int SeasonLength { get; }
    public int YearLength => SeasonLength * SeasonCount;

    public SeasonCalendar(int seasonLength, double[] growthRates) {
      if (seasonLength < 1) throw new ArgumentOutOfRangeException(nameof(seasonLength));
      if (growthRates.Length != SeasonCount) throw new ArgumentException("Expected one rate per season");
      SeasonLength = seasonLength;
      _growthRates = growthRates;
      foreach (var rate in growthRates) {
        // A rate of zero would leave the clock without an inverse.
        if (!(rate > 0)) throw new ArgumentException("Growth rates must be above zero");
        _growthPerYear += rate * seasonLength;
      }
    }

    public Season SeasonOf(int day) => (Season) (ZeroBased(day) / SeasonLength % SeasonCount);

    public int DayOfSeason(int day) => ZeroBased(day) % SeasonLength + 1;

    /// <summary>
    /// Value for the moment, eased from the previous season's over the first days of a season.
    /// The very first spring has no winter before it, so it starts at its full value.
    /// </summary>
    public float Blend(double partialDay, float[] values, double transitionDays) {
      var elapsed = Math.Max(0, partialDay - 1);
      var index = (long) (elapsed / SeasonLength);
      var current = values[index % SeasonCount];
      if (index == 0 || transitionDays <= 0) return current;
      var previous = values[(index - 1) % SeasonCount];
      var t = Smooth((elapsed - index * SeasonLength) / Math.Min(transitionDays, SeasonLength));
      return (float) (previous + (current - previous) * t);
    }

    /// <summary>How far autumn color has spread, 0 to 1. It gives way to snow as winter sets in.</summary>
    public float AutumnLevel(double partialDay, double transitionDays) {
      var elapsed = Math.Max(0, partialDay - 1);
      var season = (Season) ((long) (elapsed / SeasonLength) % SeasonCount);
      var into = elapsed % SeasonLength;
      return season switch {
          Season.Autumn => (float) Smooth(into / (SeasonLength * 0.4)),
          Season.Winter => 1f - SnowLevel(partialDay, transitionDays),
          _ => 0f
      };
    }

    public float SnowLevel(double partialDay, double transitionDays) =>
        Blend(partialDay, SnowBySeason, transitionDays);

    private static readonly float[] SnowBySeason = { 0f, 0f, 0f, 1f };

    /// <summary>Days of normal-speed growth that have passed by the given moment.</summary>
    public double GrowthClock(double partialDay) {
      var elapsed = partialDay - 1;
      var years = Math.Floor(elapsed / YearLength);
      var remaining = elapsed - years * YearLength;
      var clock = years * _growthPerYear;
      for (var i = 0; i < SeasonCount && remaining > 0; i++) {
        clock += Math.Min(remaining, SeasonLength) * _growthRates[i];
        remaining -= SeasonLength;
      }
      return clock;
    }

    /// <summary>Inverse of <see cref="GrowthClock"/>.</summary>
    public double DayAtGrowthClock(double clock) {
      var years = Math.Floor(clock / _growthPerYear);
      var remaining = clock - years * _growthPerYear;
      var elapsed = years * YearLength;
      foreach (var rate in _growthRates) {
        var seasonGrowth = rate * SeasonLength;
        if (remaining <= seasonGrowth) return elapsed + remaining / rate + 1;
        remaining -= seasonGrowth;
        elapsed += SeasonLength;
      }
      return elapsed + 1;
    }

    private static int ZeroBased(int day) => Math.Max(day, 1) - 1;

    private static double Smooth(double t) {
      t = Math.Min(1, Math.Max(0, t));
      return t * t * (3 - 2 * t);
    }
  }
}
