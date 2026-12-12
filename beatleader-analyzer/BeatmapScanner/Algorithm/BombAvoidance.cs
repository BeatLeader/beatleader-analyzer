using Analyzer.BeatmapScanner.Data;
using Parser.Map.Difficulty.V3.Grid;
using System;
using System.Collections.Generic;
using System.Linq;
using static beatleader_analyzer.BeatmapScanner.Helper.GridPosition;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>Where bombs push the hand between two swings.</summary>
internal static class BombAvoidance
{
    // Far enough to reach the edge of the grid from anywhere
    private const double FollowThrough = 6.0;
    private const double BombReach = 0.48;
    // The hand moves two columns or rows away from a bomb
    private const double ColumnsAway = 1.2;
    private const double RowsAway = 1.1;

    /// <summary>
    /// Position of the hand in meters before <paramref name="next"/>: it follows through the previous swing to the edge of
    /// the grid, then moves away from every bomb that comes where it is. Null when it meets no bomb.
    /// </summary>
    public static (double x, double y)? HandPosition(Cube previous, Cube next, List<Bomb> bombs)
    {
        if (bombs == null) return null;
        var bombsBetween = bombs.Where(b => b.BpmTime > previous.BpmTime && b.BpmTime < next.BpmTime).OrderBy(b => b.BpmTime).ToList();
        if (bombsBetween.Count == 0) return null;

        bool metBomb = false;
        double radians = previous.Direction * Math.PI / 180.0;
        var (startX, startY) = ToMeters(previous.X, previous.Y);
        double x = Math.Clamp(startX + Math.Cos(radians) * FollowThrough, LeftColumn, RightColumn);
        double y = Math.Clamp(startY + Math.Sin(radians) * FollowThrough, BottomRow, TopRow);

        foreach (var bomb in bombsBetween)
        {
            var (bombX, bombY) = ToMeters(bomb.x, bomb.y);
            if (Math.Sqrt((bombX - x) * (bombX - x) + (bombY - y) * (bombY - y)) >= BombReach) continue;

            metBomb = true;
            // Towards the middle, sideways from a bomb in an outer column, up or down from one in the top or bottom row
            if (IsAtEdge(bombX, LeftColumn, RightColumn)) x = bombX <= 0 ? bombX + ColumnsAway : bombX - ColumnsAway;
            if (IsAtEdge(bombY, BottomRow, TopRow)) y = bombY <= MiddleRow ? bombY + RowsAway : bombY - RowsAway;
            x = Math.Clamp(x, LeftColumn, RightColumn);
            y = Math.Clamp(y, BottomRow, TopRow);
        }
        return metBomb ? (x, y) : null;
    }

    private static bool IsAtEdge(double position, double low, double high) => position <= low + 0.01 || position >= high - 0.01;
}
