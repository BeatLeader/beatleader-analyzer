using Analyzer.BeatmapScanner.Data;
using System;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>How far a swing is from the natural direction of its parity: 0 along it, 1 in the opposite direction.</summary>
internal static class AngleStrain
{
    // Swings with more time than this since the previous one strain less: divided by 4 for every second more
    private const double RestStartSeconds = 0.25;
    private const double RestFalloffPerSecond = 4.0;

    /// <summary><paramref name="previous"/>: null for the first swing, which has no strain</summary>
    public static double Of(SwingData swing, SwingData previous, bool isRightHand) =>
        Of(swing, DotDirections.WristDirection(swing), previous, isRightHand);

    public static double Of(SwingData swing, double direction, SwingData previous, bool isRightHand)
    {
        if (previous == null) return 0;

        double difference = Math.Abs(NeutralAngle(swing.Forehand, isRightHand) - direction);
        double strain = (180 - Math.Abs(difference - 180)) / 180.0;

        double gap = Math.Abs(swing.Cubes[0].Seconds - previous.Cubes[^1].Seconds);
        if (gap >= RestStartSeconds) strain *= Math.Exp((RestStartSeconds - gap) * Math.Log(RestFalloffPerSecond));
        return strain;
    }
}
