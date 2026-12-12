using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Helper;
using System.Collections.Generic;
using System.Linq;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>Counts of the patterns, walls, resets... of a map.</summary>
internal static class MapStatistics
{
    // A note is an inline when it comes at most this many beats after the previous one of the same spot
    private const double InlineMaxBeats = 0.25;
    private const double SameTimeBeats = 0.001;

    public static Statistics Create(List<SwingData> swings, WallActions walls, int inlines)
    {
        int Pattern(string type) => swings.Count(s => s.PatternType == type);

        return new Statistics
        {
            Stacks = Pattern(MultiNoteClassifier.Stack),
            Towers = Pattern(MultiNoteClassifier.Tower),
            Sliders = Pattern(MultiNoteClassifier.Slider),
            CurvedSliders = Pattern(MultiNoteClassifier.CurvedSlider),
            Windows = Pattern(MultiNoteClassifier.Window),
            SlantedWindows = Pattern(MultiNoteClassifier.SlantedWindow),
            Chains = swings.Count(s => s.Cubes[0].Chain),
            DodgeWalls = walls.Dodges.Count,
            DodgeWallDuration = walls.DodgeDuration,
            CrouchWalls = walls.Crouches.Count,
            CrouchWallDuration = walls.CrouchDuration,
            ParityErrors = swings.Count(s => s.ParityErrors),
            BombAvoidances = swings.Count(s => s.BombAvoidance),
            LinearSwings = swings.Count(s => s.IsLinear),
            Inlines = inlines,
        };
    }

    /// <summary>Notes hidden behind the previous note of the same column and row, of either color.</summary>
    public static int CountInlines(List<Cube> cubes)
    {
        int count = 0;
        foreach (var spot in cubes.GroupBy(c => (c.X, c.Y)))
        {
            var beats = spot.Select(c => c.JsonTime).OrderBy(beat => beat).ToList();
            for (int i = 1; i < beats.Count; i++)
            {
                double gap = beats[i] - beats[i - 1];
                if (gap >= SameTimeBeats && gap <= InlineMaxBeats + SameTimeBeats) count++;
            }
        }
        return count;
    }

    /// <summary>Multi-note hits and chains per swing</summary>
    public static double MultiNoteShare(Statistics stats, int swingCount)
    {
        double hits = stats.Stacks + stats.Towers + stats.Sliders + stats.CurvedSliders + stats.Windows + stats.SlantedWindows + stats.Chains;
        return hits / swingCount;
    }
}
