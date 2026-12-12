using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Helper;
using Parser.Map.Difficulty.V3.Grid;
using System;
using System.Collections.Generic;
using System.Linq;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>
/// Groups the notes of a hand that are hit in one swing (Head, Tail and Pattern) and gives every note a first direction,
/// for the parity prediction.
/// </summary>
internal static class PreprocessNotes
{
    public static void Detect(List<Cube> cubes, List<Bomb> bombs, bool isRightHand)
    {
        if (cubes.Count == 0) return;

        var groups = NoteGrouping.Group(cubes);
        SetHeadDirections(groups, bombs, isRightHand);
        for (int i = 0; i < groups.Count; i++)
        {
            if (groups[i].Count > 1) SetPatternDirection(groups[i], i > 0 ? groups[i - 1] : null);
        }
    }

    private static void SetHeadDirections(List<List<Cube>> groups, List<Bomb> bombs, bool isRightHand)
    {
        Cube previous = null;
        foreach (var group in groups)
        {
            var head = group[0];
            var hand = previous == null ? null : BombAvoidance.HandPosition(previous, head, bombs);

            if (head.IsDot)
            {
                head.Direction = previous == null
                    ? NoteAngles.OfFirstDot(head.X, head.Y, isRightHand)
                    : DotDirection(head, previous, hand);
            }

            head.Head = true;
            if (group.Count > 1) group[^1].Tail = true;
            if (hand != null)
            {
                foreach (var cube in group) cube.BombAvoidance = true;
            }
            previous = head;
        }
    }

    // hand: where bombs pushed it, null without bombs
    private static double DotDirection(Cube dot, Cube previous, (double x, double y)? hand)
    {
        if (hand is var (handX, handY))
        {
            var (x, y) = GridPosition.ToMeters(dot.X, dot.Y);
            if (Math.Abs(x - handX) > 0.01 || Math.Abs(y - handY) > 0.01) return Angle(x - handX, y - handY);
        }
        return NoteAngles.OfNextDot(dot, previous, previous.Direction);
    }

    // The notes of a pattern all take its direction: from the first note to the last, or the reverse
    private static void SetPatternDirection(List<Cube> group, List<Cube> previousGroup)
    {
        var first = group[0];
        // Several notes can end it together; a stack (all at the same time) keeps the first note's direction
        float lastBeat = group[^1].BpmTime;
        var last = group.Find(c => c.BpmTime == lastBeat);
        double direction = first.Direction;

        if (first.X != last.X || first.Y != last.Y)
        {
            direction = Angle(last.X - first.X, last.Y - first.Y);
            if (previousGroup != null && ShouldReverse(direction, previousGroup[^1].Direction)) direction = Mod(direction + 180, 360);

            // An arrow tells the way: a stack of down arrows goes down even when its notes run from bottom to top
            var arrow = group.Find(c => !c.IsDot);
            if (arrow != null && Distance(direction, arrow.Direction) > 90) direction = Mod(direction + 180, 360);
        }

        foreach (var cube in group)
        {
            cube.Direction = direction;
            cube.Pattern = true;
        }
    }

    // When both ways are about as far from the previous swing's direction, the one that isn't along it is better: swings
    // alternate
    private static bool ShouldReverse(double direction, double previousDirection)
    {
        const double similarDistance = 30;
        const double sameDirection = 67.5;

        double distance = Distance(direction, previousDirection);
        double reverseDistance = Distance(Mod(direction + 180, 360), previousDirection);
        return Math.Abs(distance - reverseDistance) < similarDistance && distance < sameDirection && reverseDistance >= sameDirection;
    }

    private static double Angle(double deltaX, double deltaY) => (Math.Atan2(deltaY, deltaX) * 180.0 / Math.PI + 360.0) % 360.0;

    private static double Distance(double a, double b) => Math.Abs(Mod(a - b + 180, 360) - 180);
}
