using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Helper;
using Parser.Map.Difficulty.V3.Grid;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>Difficulty of every swing: its speed times the stress of its movement, with buffs for what happens around it.</summary>
internal static class SwingDifficulty
{
    private const double StressCap = 2.0;
    // Lower: the distance between swings matters more
    private const double DistanceFalloff = 1.0;
    private const double SpeedFalloffBase = 1.4;

    private const double AngleStrainStress = 0.05;
    private const double RepositioningStress = 0.3;
    private const double RotationStress = 0.2;

    private const double AlternatingHandsBuff = 1.05;
    // A swing is harder when the other hand plays too, within this many real seconds
    private const double BothHandsGap = 0.2;
    private const double BothHandsBuff = 1.1;
    // Swings this close to a wall get its buff, in song seconds
    private const double WallMargin = 0.5;
    private const double DodgeWallBuff = 1.1;
    private const double CrouchWallBuff = 2.0;

    private const double HardSwingWindowSeconds = 8;

    /// <summary><paramref name="swings"/>: both hands, in time order</summary>
    public static void Calculate(List<SwingData> swings, Modifiers modifiers, WallActions walls)
    {
        var otherHandGaps = OtherHandGaps(swings);

        for (int i = 0; i < swings.Count; i++)
        {
            var swing = swings[i];

            // https://www.desmos.com/calculator/mshzoffzgs
            swing.DistanceDiff = swing.HitDistance / (swing.HitDistance + DistanceFalloff) + 1;
            swing.SwingSpeed = swing.SwingFrequency * swing.DistanceDiff * modifiers.Speed;
            swing.Stress = (swing.AngleStrain * AngleStrainStress + swing.RepositioningDistance * RepositioningStress
                + swing.RotationAmount * RotationStress) * swing.DistanceDiff;
            // https://www.desmos.com/calculator/nl9wpe3fdo
            swing.LowSpeedFalloff = 1.0 - Math.Pow(SpeedFalloffBase, -swing.SwingSpeed);
            // https://www.desmos.com/calculator/ikntxtr1mz
            swing.StressMultiplier = StressCap * swing.Stress / (swing.Stress + StressCap) + 1.0;
            swing.NjsBuff = NjsBuff.Of(swing, modifiers);
            swing.IsStream = i > 0 && swings[i - 1].Cubes[0].Type != swing.Cubes[0].Type;
            swing.WallBuff = WallBuff(swing, walls);

            double difficulty = swing.SwingSpeed * swing.LowSpeedFalloff * swing.StressMultiplier * swing.NjsBuff;
            if (swing.IsStream) difficulty *= AlternatingHandsBuff;
            if (otherHandGaps[i] / Math.Max(modifiers.Speed, 0.01) <= BothHandsGap) difficulty *= BothHandsBuff;
            swing.SwingDiff = difficulty * swing.WallBuff;
        }
    }

    /// <summary>See <see cref="Ratings.HardSwingRatio"/></summary>
    public static double HardSwingRatio(List<SwingData> swings)
    {
        double hardestWindow = SwingWindows.Over(swings, HardSwingWindowSeconds)
            .Select(window => window.Difficulty / window.Count).DefaultIfEmpty(0).Max();
        if (hardestWindow <= 0) return 0;

        var hardestSwings = swings.Select(s => s.SwingDiff).OrderByDescending(d => d).Take(Math.Max(1, swings.Count / 10));
        return hardestSwings.Average() / hardestWindow;
    }

    // Song seconds from each swing to the nearest one of the other hand, infinity when it has none
    private static double[] OtherHandGaps(List<SwingData> swings)
    {
        var gaps = new double[swings.Count];

        double[] previous = [double.NegativeInfinity, double.NegativeInfinity];
        for (int i = 0; i < swings.Count; i++)
        {
            var head = swings[i].Cubes[0];
            gaps[i] = head.Seconds - previous[1 - head.Type];
            previous[head.Type] = head.Seconds;
        }

        double[] next = [double.PositiveInfinity, double.PositiveInfinity];
        for (int i = swings.Count - 1; i >= 0; i--)
        {
            var head = swings[i].Cubes[0];
            gaps[i] = Math.Min(gaps[i], next[1 - head.Type] - head.Seconds);
            next[head.Type] = head.Seconds;
        }
        return gaps;
    }

    private static double WallBuff(SwingData swing, WallActions walls)
    {
        if (walls.Crouches.Any(wall => IsNearWall(swing, wall))) return CrouchWallBuff;
        return walls.Dodges.Any(wall => IsNearWall(swing, wall)) ? DodgeWallBuff : 1.0;
    }

    private static bool IsNearWall(SwingData swing, Wall wall)
    {
        double time = swing.Cubes[0].Seconds;
        return time >= wall.Seconds - WallMargin && time <= wall.Seconds + (wall.DurationInSeconds + WallMargin);
    }
}
