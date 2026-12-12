using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Data;
using System;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>+1% per NJS above 24, up to 50 NJS.</summary>
internal static class NjsBuff
{
    private const float Start = 24;
    private const float End = 50;

    public static double Of(SwingData swing, Modifiers modifiers)
    {
        float njs = swing.Cubes[0].Njs * modifiers.Speed * modifiers.Njs;
        return 1 + 0.01 * (Math.Clamp(njs, Start, End) - Start);
    }
}
