using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Helper;
using System;
using System.Collections.Generic;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>How much the arm moves (repositioning) and the wrist turns (rotation) from one swing to the next.</summary>
internal static class SwingMovement
{
    private const double SidewaysWeight = 0.6875;
    private const double DriftWeight = 0.0625;

    /// <summary><paramref name="swings"/>: one hand's, in time order</summary>
    public static void Calculate(List<SwingData> swings)
    {
        for (int i = 1; i < swings.Count; i++)
        {
            var swing = swings[i];
            double repositioning = SidewaysDistance(swings[i - 1], swing) * SidewaysWeight;
            if (i > 1) repositioning += Drift(swings[i - 2], swings[i - 1], swing) * DriftWeight;
            double rotation = Rotation(swings[i - 1], swing);

            // A reset splits them between the swing and the one the player adds to get there
            if (swing.ParityErrors)
            {
                repositioning /= 2;
                rotation /= 2;
            }
            swing.RepositioningDistance = repositioning;
            swing.RotationAmount = rotation;
        }
    }

    // From the previous swing's exit to the entry, across the swing: movement along it is part of the swing
    private static double SidewaysDistance(SwingData previous, SwingData swing)
    {
        double deltaX = swing.EntryPosition.x - previous.ExitPosition.x;
        double deltaY = swing.EntryPosition.y - previous.ExitPosition.y;
        double perpendicular = (swing.Direction + 90) * Math.PI / 180;
        return Math.Abs(deltaX * Math.Cos(perpendicular) + deltaY * Math.Sin(perpendicular));
    }

    // Movement of the middle of the last two swings
    private static double Drift(SwingData oldest, SwingData previous, SwingData swing)
    {
        var middle = Middle(previous);
        var (fromX, fromY) = Middle(middle, Middle(oldest));
        var (toX, toY) = Middle(Middle(swing), middle);
        double deltaX = toX - fromX, deltaY = toY - fromY;
        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }

    private static (double x, double y) Middle(SwingData swing) => Middle(swing.EntryPosition, swing.ExitPosition);

    private static (double x, double y) Middle((double x, double y) a, (double x, double y) b) => ((a.x + b.x) / 2, (a.y + b.y) / 2);

    // 0 when the swing goes straight back (straight on for a reset), 1 for half a turn away from that
    private static double Rotation(SwingData previous, SwingData swing)
    {
        double turn = Math.Abs(AngleDifference(DotDirections.WristDirection(previous), DotDirections.WristDirection(swing)));
        return (swing.ParityErrors ? turn : Math.Abs(turn - 180)) / 180;
    }
}
