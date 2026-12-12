using Analyzer.BeatmapScanner.Data;
using System;
using System.Collections.Generic;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>
/// Sustained jumps: a hand going back and forth fast between the same two spots, one note per swing. Players swing straight
/// along the line between the notes whatever the arrows, so the arrows of these runs take that line as their direction.
/// Otherwise the same jump is rated differently for a small change of its arrows.
/// </summary>
public static class SustainedJumps
{
    /// <summary>Fewest swings in a run; 0 turns it off</summary>
    public static int MinSwings { get; set; } = 8;
    /// <summary>Longest time between two swings of a run</summary>
    public static double MaxGapSeconds { get; set; } = 0.2;
    /// <summary>Only jumps that change both column and row: streams along a column are cut at an angle, not straight</summary>
    public static bool DiagonalOnly { get; set; } = true;
    /// <summary>Arrows further than this from the line keep their direction</summary>
    public static double MaxBendDegrees { get; set; } = 30;

    /// <summary>Sets a setting by name, for experiments</summary>
    public static void Set(string name, double value)
    {
        var property = typeof(SustainedJumps).GetProperty(name) ?? throw new ArgumentException(name);
        property.SetValue(null, property.PropertyType == typeof(bool) ? value != 0 : Convert.ChangeType(value, property.PropertyType));
    }

    /// <summary><paramref name="swings"/>: one hand's, in time order</summary>
    public static void Apply(List<SwingData> swings, bool strictAngles)
    {
        if (MinSwings <= 0) return;

        double maxBend = Math.Min(MaxBendDegrees, CutTolerance.Degrees(strictAngles));
        int start = 0;
        for (int i = 1; i <= swings.Count; i++)
        {
            bool isJump = i < swings.Count && IsJump(swings[i - 1], swings[i]);
            bool isBack = i - start < 2 || (i < swings.Count && SameSpot(swings[i], swings[i - 2]));
            if (isJump && isBack) continue;

            if (i - start >= MinSwings)
            {
                // Not the first swing: it comes from elsewhere
                for (int j = start + 1; j < i; j++) Straighten(swings[j], swings[j - 1], maxBend);
            }
            // A jump to a new spot starts the next run from the swing before it
            start = isJump ? i - 1 : i;
        }
    }

    private static bool IsJump(SwingData previous, SwingData swing)
    {
        if (!IsSingle(previous) || !IsSingle(swing) || swing.ParityErrors) return false;

        Cube from = previous.Cubes[0], to = swing.Cubes[0];
        if (to.Seconds - from.Seconds > MaxGapSeconds) return false;
        return DiagonalOnly ? to.X != from.X && to.Y != from.Y : !SameSpot(previous, swing);
    }

    private static bool IsSingle(SwingData swing) => swing.Cubes.Count == 1 && !swing.Cubes[0].BombAvoidance;

    private static bool SameSpot(SwingData a, SwingData b) => a.Cubes[0].X == b.Cubes[0].X && a.Cubes[0].Y == b.Cubes[0].Y;

    private static void Straighten(SwingData swing, SwingData previous, double maxBend)
    {
        Cube from = previous.Cubes[0], to = swing.Cubes[0];
        if (to.IsDot) return;

        var (fromX, fromY) = GridPosition.ToMeters(from.X, from.Y);
        var (toX, toY) = GridPosition.ToMeters(to.X, to.Y);
        double line = Mod(Math.Atan2(toY - fromY, toX - fromX) * 180.0 / Math.PI, 360);
        if (Math.Abs(AngleDifference(to.Direction, line)) <= maxBend) SwingPath.SetDirection(swing, line);
    }
}
