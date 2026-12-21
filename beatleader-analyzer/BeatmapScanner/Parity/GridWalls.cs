#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Parser.Map.Difficulty.V3.Grid;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>
/// The walls the model gets: only those that touch the 4x3 grid, cut to its 4 columns. Walls around it are decoration, and
/// their count and positions would change the model's inputs. The map's own walls stay as they are.
/// </summary>
internal static class GridWalls
{
    private const int Columns = 4;
    private const int Rows = 3;
    // Mapping Extensions positions and sizes: thousandths of a column or row, from 1000 or -1000
    private const int Precision = 1000;

    public static List<Wall> Select(List<Wall> walls) => walls.Select(OnGrid).OfType<Wall>().ToList();

    // Null when it's out of the grid
    private static Wall? OnGrid(Wall wall)
    {
        int x = Thousandths(wall.x), y = Thousandths(wall.y);
        int otherX = x + Thousandths(wall.Width);
        int left = Math.Min(x, otherX), right = Math.Max(x, otherX);
        // A wall without width in the first column is on the grid
        if (left >= Columns * Precision || (left < 0 && right <= 0)) return null;
        if (y >= Rows * Precision || (y < 0 && y + Thousandths(wall.Height) <= 0)) return null;

        // Whole columns and rows, like the walls of the training
        int firstColumn = Math.Max(left, 0) / Precision;
        int endColumn = (Math.Min(right, Columns * Precision) + Precision - 1) / Precision;
        int row = Math.Max(y, 0) / Precision;
        if (wall.x == firstColumn && wall.y == row && wall.Width == endColumn - firstColumn) return wall;

        return new Wall
        {
            Beats = wall.Beats,
            Seconds = wall.Seconds,
            BpmTime = wall.BpmTime,
            DurationInBeats = wall.DurationInBeats,
            DurationInSeconds = wall.DurationInSeconds,
            x = firstColumn,
            y = row,
            Width = endColumn - firstColumn,
            Height = wall.Height,
        };
    }

    private static int Thousandths(int value) => value switch
    {
        >= Precision => value - Precision,
        <= -Precision => value + Precision,
        _ => value * Precision,
    };
}
