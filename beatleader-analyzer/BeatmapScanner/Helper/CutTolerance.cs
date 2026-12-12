using System;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>How far from its arrow a note can be cut: 60 degrees on each side, 40 with Strict Angles, less a safety margin.</summary>
internal static class CutTolerance
{
    private const double Default = 60.0;
    private const double Strict = 40.0;
    private const double Margin = 8.0;

    public static double Degrees(bool strictAngles) => (strictAngles ? Strict : Default) - Margin;

    /// <summary>The direction, moved to the nearest edge of the arrow's tolerance when it's outside</summary>
    public static double Clamp(double direction, double arrowDirection, bool strictAngles)
    {
        double tolerance = Degrees(strictAngles);
        double difference = AngleDifference(arrowDirection, direction);
        if (Math.Abs(difference) <= tolerance) return direction;
        return Mod(arrowDirection + (difference > 0 ? tolerance : -tolerance), 360);
    }
}
