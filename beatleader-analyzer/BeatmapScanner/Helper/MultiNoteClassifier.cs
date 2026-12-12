using Analyzer.BeatmapScanner.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>Names the swings with several notes: stacks, towers, windows and sliders.</summary>
internal static class MultiNoteClassifier
{
    public const string Single = "Single";
    public const string Stack = "Stack";
    public const string Tower = "Tower";
    public const string Window = "Window";
    public const string SlantedWindow = "Slanted Window";
    public const string Slider = "Slider";
    public const string CurvedSlider = "Curved Slider";
    /// <summary>Notes at the same time in any other shape</summary>
    public const string Other = "Multi-Note";

    private const float SameTimeBeats = 0.001f;

    public static void Label(List<SwingData> swings)
    {
        foreach (var swing in swings) swing.PatternType = Classify(swing);
    }

    private static string Classify(SwingData swing)
    {
        var notes = swing.Cubes;
        if (notes.Count == 1) return Single;
        if (notes.Any(n => Math.Abs(n.BpmTime - notes[0].BpmTime) > SameTimeBeats)) return IsCurved(notes) ? CurvedSlider : Slider;
        if (notes.Count == 2 && IsAlongDirection(notes[0], notes[1], swing.Direction))
        {
            if (AreAdjacent(notes[0], notes[1])) return Stack;
            return IsSlanted(notes[0], notes[1]) ? SlantedWindow : Window;
        }
        return notes.Count == 3 && IsTower(notes) ? Tower : Other;
    }

    private static bool AreAdjacent(Cube a, Cube b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) == 1;

    // Three adjacent notes in a line
    private static bool IsTower(List<Cube> notes)
    {
        var ordered = notes.OrderBy(n => n.X).ThenBy(n => n.Y).ToList();
        return AreAdjacent(ordered[0], ordered[1]) && AreAdjacent(ordered[1], ordered[2]) && !IsCurved(ordered);
    }

    private static bool IsCurved(List<Cube> notes)
    {
        for (int i = 2; i < notes.Count; i++)
        {
            Cube a = notes[i - 2], b = notes[i - 1], c = notes[i];
            if ((b.X - a.X) * (c.Y - b.Y) != (b.Y - a.Y) * (c.X - b.X)) return true;
        }
        return false;
    }

    // Two notes with the same arrow, which doesn't point from one to the other (a knight's move apart, for example)
    private static bool IsSlanted(Cube a, Cube b)
    {
        if (a.IsDot || a.CutDirection != b.CutDirection) return false;

        int columns = Math.Abs(a.X - b.X), rows = Math.Abs(a.Y - b.Y);
        if (columns == 0 || rows == 0 || columns == rows) return false;

        double angle = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180.0 / Math.PI;
        return !IsSameDir(angle, DirectionToDegree[a.CutDirection] + a.AngleOffset, 5.0);
    }

    // Whether the line between the notes goes the way of the swing, in either order
    private static bool IsAlongDirection(Cube a, Cube b, double direction)
    {
        int columns = b.X - a.X, rows = b.Y - a.Y;
        return direction switch
        {
            >= 67.5 and <= 112.5 or >= 247.5 and <= 292.5 => columns == 0 && rows != 0,
            <= 22.5 or >= 337.5 or >= 157.5 and <= 202.5 => rows == 0 && columns != 0,
            > 22.5 and < 67.5 or > 202.5 and < 247.5 => columns * rows > 0,
            _ => columns * rows < 0,
        };
    }
}
