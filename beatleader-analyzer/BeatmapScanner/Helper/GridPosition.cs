using System;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>
/// Grid positions in meters: x = 0 is the middle of the four columns, y = 0 the center of the bottom row. The rows aren't
/// evenly spaced in the game.
/// </summary>
internal static class GridPosition
{
    public const double ColumnSpacing = 0.6;
    private const double BottomToMiddleRow = 0.55;
    private const double MiddleToTopRow = 0.5;
    private const double HalfNoteHeight = 0.275;

    /// <summary>How far before and after a note's center the saber enters and leaves it</summary>
    private const double HalfNote = 0.3;

    public const double LeftColumn = -1.5 * ColumnSpacing;
    public const double RightColumn = 1.5 * ColumnSpacing;
    public const double BottomRow = 0;
    public const double MiddleRow = BottomToMiddleRow;
    public const double TopRow = BottomToMiddleRow + MiddleToTopRow;

    public static double ColumnToMeters(double column) => (column - 1.5) * ColumnSpacing;

    /// <summary>Outside of the grid, the outer edge of the nearest row</summary>
    public static double RowToMeters(double row)
    {
        if (row < 0) return BottomRow - HalfNoteHeight;
        if (row > 2) return TopRow + HalfNoteHeight;
        return row <= 1 ? row * BottomToMiddleRow : BottomToMiddleRow + (row - 1) * MiddleToTopRow;
    }

    public static (double x, double y) ToMeters(double column, double row) => (ColumnToMeters(column), RowToMeters(row));

    public static (double x, double y) Move((double x, double y) position, double direction, double distance)
    {
        double radians = ToRadians(direction);
        return (position.x + Math.Cos(radians) * distance, position.y + Math.Sin(radians) * distance);
    }

    /// <summary>Where the saber enters a note at this position, cutting in this direction</summary>
    public static (double x, double y) EntryOf((double x, double y) note, double direction) => Move(note, direction, -HalfNote);

    /// <summary>Where the saber leaves it</summary>
    public static (double x, double y) ExitOf((double x, double y) note, double direction) => Move(note, direction, HalfNote);
}
