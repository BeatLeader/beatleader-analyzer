using Analyzer.BeatmapScanner.Data;
using System;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;
using static beatleader_analyzer.BeatmapScanner.Helper.GridPosition;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>Directions guessed from where the notes are.</summary>
internal static class NoteAngles
{
    // How far the hand goes past a note, in meters
    private const double FollowThrough = 1.5 * ColumnSpacing;

    public static double Between((double x, double y) from, (double x, double y) to) =>
        Mod(Math.Atan2(to.y - from.y, to.x - from.x) * (180.0 / Math.PI), 360);

    /// <summary>
    /// Direction of a dot cut after <paramref name="previous"/>: from where the hand ends up after that swing to the dot,
    /// never along the previous direction (swings alternate).
    /// </summary>
    public static double OfNextDot(Cube dot, Cube previous, double previousDirection)
    {
        var hand = Move(ToMeters(previous.X, previous.Y), previousDirection, FollowThrough);
        var target = ToMeters(dot.X, dot.Y);
        if (Math.Abs(hand.x - target.x) < 0.001 && Math.Abs(hand.y - target.y) < 0.001) return Reverse(previousDirection);

        double angle = Between(hand, target);
        return IsSameDir(angle, previousDirection) ? Reverse(angle) : angle;
    }

    /// <summary>Direction of a dot that starts the map</summary>
    public static double OfFirstDot(int column, int row, bool isRightHand)
    {
        // By row from the bottom, then by column from the left; the left hand is the mirror image
        double[][] rightHand =
        [
            [225, 225, 270, 315],
            [180, 225, 270, 315],
            [135, 135, 90, 45],
        ];
        if (column is < 0 or > 3 || row is < 0 or > 2) return 270;
        return isRightHand ? rightHand[row][column] : Mod(180 - rightHand[row][3 - column], 360);
    }
}
