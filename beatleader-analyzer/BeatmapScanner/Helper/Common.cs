using System;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>Angles (degrees, counter-clockwise, 0 = right) and cut directions.</summary>
internal static class Common
{
    /// <summary>Cut direction of dot notes</summary>
    public const int Dot = 8;

    /// <summary>Angle of each cut direction: up, down, left, right, up-left, up-right, down-left, down-right, dot</summary>
    public static readonly int[] DirectionToDegree = [90, 270, 180, 0, 135, 45, 225, 315, 270];

    /// <summary>Natural swing direction of a hand for a parity</summary>
    public static double NeutralAngle(bool forehand, bool isRightHand) => forehand
        ? (isRightHand ? 247.5 : 292.5)
        : (isRightHand ? 67.5 : 112.5);

    public static double ToRadians(double degrees) => degrees * (Math.PI / 180.0);

    /// <summary>Modulo that is never negative</summary>
    public static double Mod(double x, double m) => (x % m + m) % m;

    /// <summary>Signed difference b - a, between -180 and 180</summary>
    public static double AngleDifference(double a, double b) => (b - a + 540) % 360 - 180;

    public static double Reverse(double direction) => direction >= 180 ? direction - 180 : direction + 180;

    /// <summary>Whether two directions are less than <paramref name="limit"/> degrees apart</summary>
    public static bool IsSameDir(double a, double b, double limit = 67.5)
    {
        double difference = Math.Abs(Mod(a, 360) - Mod(b, 360));
        return Math.Min(difference, 360 - difference) < limit;
    }
}
