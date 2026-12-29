using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Data;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>
/// Pass rating: the average swing difficulty of the map's hardest 4, 8, 16 and 32 seconds, lowered when one hand does most
/// of the work. docs/ratings.md tells how the constants were chosen.
/// </summary>
public static class PassRating
{
    // Recalibrate it when the swing difficulty or the windows change
    private const double Scale = 0.6917;
    // Nerf of maps played with one hand only
    public static double OneHandNerf { get; set; } = 0.343;

    // Real time: windows counted in swings would only last a few seconds on fast maps
    private static readonly double[] WindowSeconds = [4, 8, 16, 32];

    // Windows with fewer swings per second than the reference count less: average x (density / reference)^weight
    private const double DensityReference = 8;
    private const double DensityWeight = 0.25;

    // Linear swings have almost no stress even though the arm covers the whole height, which underrates mostly linear maps
    private const double LinearBonusStart = 0.3;
    public static double LinearBonusSlope { get; set; } = 0.15;

    /// <summary>The pass before <see cref="LinearBonus"/>. Swings in time order.</summary>
    internal static double Calculate(List<SwingData> red, List<SwingData> blue, List<SwingData> both, Modifiers modifiers)
    {
        if (both.Count == 0) return 0;

        bool twoHanded = red.Count > 1 && blue.Count > 1;
        double redPass = HardestWindows(red, modifiers, DensityReference / 2);
        double bluePass = HardestWindows(blue, modifiers, DensityReference / 2);
        double pass = HardestWindows(both, modifiers, twoHanded ? DensityReference : DensityReference / 2);

        double handBalance = HandBalance(Math.Min(redPass, bluePass), Math.Max(redPass, bluePass), pass);
        // https://www.desmos.com/calculator/ibkvqjsuoo
        double oneHandMultiplier = 1.0 - (1.0 - handBalance) * OneHandNerf;
        return pass * oneHandMultiplier * Scale;
    }

    public static double LinearBonus(double linearShare) => 1 + LinearBonusSlope * Math.Max(0, linearShare - LinearBonusStart);

    // 0 when only one hand plays, 1 when both are as hard
    private static double HandBalance(double easierHand, double harderHand, double both)
    {
        if (harderHand <= 0 && both <= 0) return 1.0;
        return Math.Min(easierHand / Math.Max(Math.Min(harderHand, both), 0.0001), 1.0);
    }

    private static double HardestWindows(List<SwingData> swings, Modifiers modifiers, double densityReference)
    {
        double sum = 0;
        foreach (double seconds in WindowSeconds)
        {
            sum += HardestWindow(swings, seconds, modifiers, densityReference) * (1.0 / WindowSeconds.Length);
        }
        return sum;
    }

    // Density is in song time: the swing difficulty already includes the speed modifier
    private static double HardestWindow(List<SwingData> swings, double realSeconds, Modifiers modifiers, double densityReference)
    {
        if (swings.Count < 2) return 0;

        double DensityFactor(double swingsPerSecond) => Math.Pow(Math.Min(swingsPerSecond / densityReference, 1.0), DensityWeight);

        double songSeconds = realSeconds * Math.Max(modifiers.Speed, 0.01);
        var windows = SwingWindows.Over(swings, songSeconds)
            .Select(window => window.Difficulty / window.Count * DensityFactor(window.Count / songSeconds))
            .ToList();
        if (windows.Count > 0) return windows.Max();

        // The map is shorter than the window: the rest of the window counts as rest
        double length = (double)swings[^1].Cubes[0].Seconds - swings[0].Cubes[0].Seconds;
        return swings.Sum(s => s.SwingDiff) / swings.Count * Math.Min(1, length / songSeconds) * DensityFactor(swings.Count / Math.Max(length, 1));
    }
}
