using Analyzer.BeatmapScanner.Data;
using System;
using System.Collections.Generic;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>Groups the notes of a hand that are hit in one swing: stacks, windows, sliders...</summary>
internal static class NoteGrouping
{
    private const float SameTimeSeconds = 0.001f;
    // Longest time between two notes of one swing, where top players stop hitting them together (docs/ratings.md). In seconds
    // and not in distance: the NJS doesn't change how a pattern is played.
    private const float SliderMaxSeconds = 0.07f;
    private const float DotSliderMaxSeconds = 0.055f;
    // Notes closer than this are always one swing (reversed or misaligned sliders)
    private const float AlwaysGroupedSeconds = 0.02f;

    /// <summary><paramref name="cubes"/> in time order</summary>
    public static List<List<Cube>> Group(List<Cube> cubes)
    {
        var groups = new List<List<Cube>>();
        for (int i = 0; i < cubes.Count; i += groups[^1].Count) groups.Add(GroupFrom(cubes, i));
        return groups;
    }

    private static List<Cube> GroupFrom(List<Cube> cubes, int start)
    {
        var head = cubes[start];
        var group = new List<Cube> { head };
        // Beats between the notes of a slider for one cell of distance, from its first two notes
        float? beatsPerCell = null;

        for (int i = start + 1; i < cubes.Count; i++)
        {
            var cube = cubes[i];
            float seconds = Math.Abs(cube.Seconds - group[^1].Seconds);
            if (seconds >= SameTimeSeconds)
            {
                float beats = cube.JsonTime - head.JsonTime;
                float cells = Math.Max(Math.Max(Math.Abs(head.X - cube.X), Math.Abs(head.Y - cube.Y)), 1);

                bool isSlider = ContinuesSlider(head, cube) && seconds <= MaxSeconds(head, cube) && beats <= (beatsPerCell ?? 1000) * cells * 2;
                if (!isSlider && seconds > AlwaysGroupedSeconds) break;
                beatsPerCell ??= beats / cells;
            }
            group.Add(cube);
        }
        return group;
    }

    // A slider that starts with a dot, or stays in place, has no path to follow
    private static float MaxSeconds(Cube head, Cube cube) =>
        head.IsDot || (head.X == cube.X && head.Y == cube.Y) ? DotSliderMaxSeconds : SliderMaxSeconds;

    // Whether the note can be part of a slider that starts at head: it has to be in the direction of the arrows. Dots take
    // the direction of the slider.
    private static bool ContinuesSlider(Cube head, Cube cube)
    {
        if (head.X == cube.X && head.Y == cube.Y) return cube.IsDot;

        double angle = Math.Atan2(cube.Y - head.Y, cube.X - head.X) * (180.0 / Math.PI);
        if (angle < 0) angle += 360.0;

        if (head.IsDot && cube.IsDot)
        {
            head.Direction = angle;
            cube.Direction = angle;
            return true;
        }
        if (cube.IsDot)
        {
            if (!IsSameDir(angle, head.Direction)) return false;
            cube.Direction = head.Direction;
            return true;
        }
        if (head.IsDot)
        {
            if (!IsSameDir(angle, cube.Direction)) return false;
            head.Direction = cube.Direction;
            return true;
        }
        return IsSameDir(head.Direction, cube.Direction) && (IsSameDir(angle, cube.Direction) || IsSameDir(angle, head.Direction));
    }
}
