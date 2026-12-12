using Analyzer.BeatmapScanner.Data;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;
using static beatleader_analyzer.BeatmapScanner.Helper.GridPosition;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>
/// Direction of single dots as top players cut them, fitted on their replays: closer to the natural direction of the parity,
/// plus an offset for the position of the note (the arc of the arm). The offset moves the saber but isn't wrist work, so
/// angle strain and rotation leave it out.
/// </summary>
internal static class DotDirections
{
    // Share of the way to the parity's natural direction
    private const double NeutralPull = 0.6;

    // Right hand, in degrees counter-clockwise: [row][column]. The left hand uses the mirror image.
    private static readonly double[][] BackhandArc =
    [
        [0.0, 9.8, -11.1, -25.8],
        [21.9, 12.4, 0.5, -14.0],
        [0.0, 17.4, 6.7, -1.9],
    ];
    private static readonly double[][] ForehandArc =
    [
        [-19.0, -10.1, 11.8, 25.0],
        [-29.9, -17.8, 23.1, 38.5],
        [0.0, -17.7, 36.1, 41.7],
    ];

    public static bool IsSingleDot(SwingData swing) => swing.Cubes.Count == 1 && swing.Cubes[0].IsDot && !swing.Cubes[0].Chain;

    public static void Apply(SwingData swing)
    {
        var dot = swing.Cubes[0];
        bool isRightHand = dot.Type == 1;
        double neutral = NeutralAngle(swing.Forehand, isRightHand);
        double direction = Mod(swing.Direction + NeutralPull * AngleDifference(swing.Direction, neutral), 360);

        swing.ArcOffset = ArcOffset(dot, swing.Forehand, isRightHand);
        swing.Direction = Mod(direction + swing.ArcOffset, 360);

        var center = ToMeters(dot.X, dot.Y);
        swing.EntryPosition = EntryOf(center, swing.Direction);
        swing.ExitPosition = ExitOf(center, swing.Direction);
    }

    /// <summary>The swing's direction for angle strain and rotation: without the arm's arc</summary>
    public static double WristDirection(SwingData swing) => Mod(swing.Direction - swing.ArcOffset, 360);

    private static double ArcOffset(Cube dot, bool forehand, bool isRightHand)
    {
        if (dot.X is < 0 or > 3 || dot.Y is < 0 or > 2) return 0;
        var arc = forehand ? ForehandArc : BackhandArc;
        return isRightHand ? arc[dot.Y][dot.X] : -arc[dot.Y][3 - dot.X];
    }
}
