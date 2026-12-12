using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Helper;
using System;
using System.Collections.Generic;
using System.Linq;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>Turns the notes of a hand into swings, with their direction, positions and movement.</summary>
internal static class SwingCreation
{
    private const double SameTimeFrequency = 64;
    private const double AngleStrainScale = 4;
    private const double LinearTolerance = 22.5;

    /// <summary><paramref name="cubes"/>: preprocessed and with their parity, in time order</summary>
    public static List<SwingData> Create(List<Cube> cubes, bool isRightHand, Modifiers modifiers)
    {
        var swings = GroupBySwing(cubes).Select(notes => new SwingData(notes)).ToList();
        if (swings.Count == 0) return swings;

        foreach (var swing in swings) SwingPath.SetFromNotes(swing, modifiers.StrictAngles);
        OrderNotes(swings, isRightHand);
        SetFrequencies(swings);
        SetDirections(swings, modifiers);

        for (int i = 0; i < swings.Count; i++)
        {
            var previous = i > 0 ? swings[i - 1] : null;
            swings[i].AngleStrain = AngleStrain.Of(swings[i], previous, isRightHand) * AngleStrainScale;
            if (i > 0) swings[i].HitDistance = Distance(previous.EntryPosition, swings[i].EntryPosition);
        }
        FlagLinearSwings(swings);
        SwingMovement.Calculate(swings);
        return swings;
    }

    // A swing starts at its Head and ends at its Tail or before the next Head
    private static List<List<Cube>> GroupBySwing(List<Cube> cubes)
    {
        var groups = new List<List<Cube>>();
        bool isOpen = false;
        foreach (var cube in cubes)
        {
            if (cube.Head || !isOpen) groups.Add([cube]);
            else groups[^1].Add(cube);
            isOpen = (cube.Head || isOpen) && !cube.Tail;
        }
        return groups;
    }

    // Orders the notes of each swing along its direction
    private static void OrderNotes(List<SwingData> swings, bool isRightHand)
    {
        for (int i = 0; i < swings.Count; i++)
        {
            var swing = swings[i];
            if (swing.Cubes.Count == 1) continue;

            if (swing.Cubes.All(c => c.IsDot))
            {
                swing.Direction = DirectionOfDots(swing, i > 0 ? swings[i - 1] : null, isRightHand);
                foreach (var cube in swing.Cubes) cube.Direction = swing.Direction;
            }

            double radians = swing.Direction * Math.PI / 180.0;
            double cos = Math.Cos(radians), sin = Math.Sin(radians);
            swing.Cubes = swing.Cubes.OrderBy(c => c.X * cos + c.Y * sin).ToList();
            foreach (var cube in swing.Cubes)
            {
                cube.Head = cube == swing.Cubes[0];
                cube.Tail = cube == swing.Cubes[^1];
            }
            swing.BpmTime = swing.Cubes[0].BpmTime;
        }
    }

    // Dots only: the line from the first to the last, in the way that strains less, unless it's the previous swing's direction
    private static double DirectionOfDots(SwingData swing, SwingData previous, bool isRightHand)
    {
        Cube first = swing.Cubes[0], last = swing.Cubes[^1];
        double angle = Math.Atan2(last.Y - first.Y, last.X - first.X) * (180.0 / Math.PI);
        if (angle < 0) angle += 360.0;
        double reverse = (angle + 180.0) % 360.0;

        bool angleStrainsLess = AngleStrain.Of(swing, angle, previous, isRightHand) <= AngleStrain.Of(swing, reverse, previous, isRightHand);
        var (best, other) = angleStrainsLess ? (angle, reverse) : (reverse, angle);
        return previous != null && IsSameDir(best, previous.Direction, 45) ? other : best;
    }

    private static void SetFrequencies(List<SwingData> swings)
    {
        for (int i = 1; i < swings.Count; i++)
        {
            float gap = swings[i].Cubes[0].Seconds - swings[i - 1].Cubes[0].Seconds;
            if (gap == 0)
            {
                swings[i].SwingFrequency = SameTimeFrequency;
                continue;
            }
            swings[i].SwingFrequency = 1 / gap;
            // A reset adds a motion in the same time
            if (swings[i].ParityErrors) swings[i].SwingFrequency *= 2;
        }
    }

    private static void SetDirections(List<SwingData> swings, Modifiers modifiers)
    {
        for (int i = 1; i < swings.Count; i++)
        {
            // Swings after bombs already have a direction that avoids them
            if (swings[i].Cubes[0].BombAvoidance || DotDirections.IsSingleDot(swings[i])) continue;
            SwingPath.BendTowardsPath(swings[i], swings[i - 1], modifiers);
        }
        foreach (var swing in swings)
        {
            if (DotDirections.IsSingleDot(swing)) DotDirections.Apply(swing);
            ModelDirections.Apply(swing, modifiers.StrictAngles);
        }
        SustainedJumps.Apply(swings, modifiers.StrictAngles);
    }

    // Linear: the swing goes back the way the previous one came from, along the line between their notes. The first swing of
    // a linear run isn't flagged.
    private static void FlagLinearSwings(List<SwingData> swings)
    {
        bool wasLinear = true;
        for (int i = 1; i < swings.Count; i++)
        {
            bool isLinear = IsLinear(swings[i - 1], swings[i]);
            swings[i].IsLinear = isLinear && wasLinear;
            wasLinear = isLinear;
        }
    }

    private static bool IsLinear(SwingData previous, SwingData swing)
    {
        double wayBack = Reverse(previous.Direction);
        if (!IsSameDir(wayBack, swing.Direction, LinearTolerance)) return false;

        double deltaX = swing.Cubes[0].X - previous.Cubes[^1].X;
        double deltaY = swing.Cubes[0].Y - previous.Cubes[^1].Y;
        if (deltaX == 0 && deltaY == 0) return true;
        return IsSameDir(wayBack, Mod(Math.Atan2(deltaY, deltaX) * 180.0 / Math.PI, 360), LinearTolerance);
    }

    private static double Distance((double x, double y) a, (double x, double y) b)
    {
        double deltaX = b.x - a.x, deltaY = b.y - a.y;
        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }
}
