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
        if (notes.Count == 2 && IsAlongArrows(notes[0], notes[1]))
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

    // Two notes whose line isn't straight or diagonal (a knight's move apart, for example), unless their arrows differ or are
    // turned to point from one to the other. A dot goes with any arrow.
    private static bool IsSlanted(Cube a, Cube b)
    {
        if (!a.IsDot && !b.IsDot && a.CutDirection != b.CutDirection) return false;

        int columns = Math.Abs(a.X - b.X), rows = Math.Abs(a.Y - b.Y);
        if (columns == 0 || rows == 0 || columns == rows) return false;

        var arrow = a.IsDot ? b : a;
        return arrow.IsDot || !IsSameDir(AngleBetween(a, b), ArrowAngle(arrow), 5.0);
    }

    // Whether the line between the notes goes the way of one of their arrows, in either order. Not the way of the swing: that's
    // how players hit it, which can be far from the arrows.
    private static bool IsAlongArrows(Cube a, Cube b)
    {
        if (a.IsDot && b.IsDot) return true;

        double line = AngleBetween(a, b);
        bool IsAlong(Cube note)
        {
            if (note.IsDot) return false;
            double arrow = ArrowAngle(note);
            return IsSameDir(line, arrow) || IsSameDir(line + 180, arrow);
        }
        return IsAlong(a) || IsAlong(b);
    }

    private static double AngleBetween(Cube a, Cube b) => Math.Atan2(b.Y - a.Y, b.X - a.X) * 180.0 / Math.PI;

    private static double ArrowAngle(Cube note) => DirectionToDegree[note.CutDirection] + note.AngleOffset;
}
