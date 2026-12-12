using Analyzer.BeatmapScanner.Data;
using System;
using System.Collections.Generic;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>Peak sustained speed of a map, and the resets that are too fast for it.</summary>
internal static class SwingSpeed
{
    private const int PeakSwings = 4;
    private const int SustainedSwings = 8;

    /// <summary>Highest EBPM of a hand over 4 swings in a row</summary>
    public static double PeakEbpm(List<SwingData> red, List<SwingData> blue) => PeakEbpm(red, blue, PeakSwings);

    /// <summary>
    /// Resets faster than the map's fastest 8 swings are probably wrong predictions: they're flagged, and lose the doubled
    /// frequency that resets get.
    /// </summary>
    public static void HalveFalseResets(List<SwingData> swings, List<SwingData> red, List<SwingData> blue)
    {
        double sustainedEbpm = PeakEbpm(red, blue, SustainedSwings);
        foreach (var swing in swings)
        {
            if (swing.ParityErrors && Ebpm(swing.SwingFrequency) > sustainedEbpm + 1)
            {
                swing.FalsePositive = true;
                swing.SwingFrequency /= 2;
            }
        }
    }

    private static double PeakEbpm(List<SwingData> red, List<SwingData> blue, int windowSwings) =>
        Math.Max(PeakEbpm(red, windowSwings), PeakEbpm(blue, windowSwings));

    private static double PeakEbpm(List<SwingData> hand, int windowSwings)
    {
        if (hand.Count < 2) return 0;

        int window = Math.Min(windowSwings, hand.Count);
        double peak = 0;
        for (int start = 0; start <= hand.Count - window; start++)
        {
            double sum = 0;
            for (int i = start; i < start + window; i++) sum += hand[i].SwingFrequency;
            peak = Math.Max(peak, Ebpm(sum / window));
        }
        return peak;
    }

    // EBPM counts one swing per half beat
    private static double Ebpm(double swingsPerSecond) => swingsPerSecond * 60.0 / 2;
}
