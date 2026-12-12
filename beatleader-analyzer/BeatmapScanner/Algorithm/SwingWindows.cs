using Analyzer.BeatmapScanner.Data;
using System.Collections.Generic;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>Sliding windows of a fixed duration over the swings of a map.</summary>
internal static class SwingWindows
{
    /// <summary>
    /// Total swing difficulty and swing count of the window that starts at each swing, as long as it ends before the last
    /// swing. <paramref name="swings"/> in time order, <paramref name="seconds"/> in song time.
    /// </summary>
    public static IEnumerable<(double Difficulty, int Count)> Over(List<SwingData> swings, double seconds)
    {
        double lastSwing = swings[^1].Cubes[0].Seconds;
        double sum = 0;
        int end = 0;
        for (int start = 0; start < swings.Count; start++)
        {
            double windowEnd = swings[start].Cubes[0].Seconds + seconds;
            if (windowEnd > lastSwing) yield break;

            for (; end < swings.Count && swings[end].Cubes[0].Seconds < windowEnd; end++) sum += swings[end].SwingDiff;
            yield return (sum, end - start);
            sum -= swings[start].SwingDiff;
        }
    }
}
