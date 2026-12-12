using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Helper;
using Parser.Map.Difficulty.V3.Base;
using Parser.Map.Difficulty.V3.Grid;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>The whole analysis of a difficulty: notes to swings, then the swings' difficulty, pass, tech and statistics.</summary>
internal static class AnalyzeMap
{
    private const int MinNotesPerHand = 3;

    public static Ratings Rate(DifficultyV3 map, Modifiers modifiers)
    {
        var cubes = CubeCreation.Create(map.Notes, map.Chains);
        int inlines = MapStatistics.CountInlines(cubes);
        var walls = WallClassifier.Classify(map.Walls);

        var swings = CreateSwings(cubes, map.Bombs, map.Walls, modifiers);
        SortByTime(swings, s => s.Cubes[0].Seconds);
        var red = swings.Where(s => s.Cubes[0].Type == 0).ToList();
        var blue = swings.Where(s => s.Cubes[0].Type == 1).ToList();

        SwingSpeed.HalveFalseResets(swings, red, blue);
        SwingDifficulty.Calculate(swings, modifiers, walls);
        double pass = PassRating.Calculate(red, blue, swings, modifiers);
        // With the pass before its linear bonus. Sorts the swings by tech.
        double tech = TechRating.Calculate(swings, pass, modifiers);
        SortByTime(swings, s => s.Cubes[0].BpmTime);

        double linearShare = swings.Count > 0 ? swings.Count(s => s.IsLinear) / (double)swings.Count : 0;
        MultiNoteClassifier.Label(swings);
        var statistics = MapStatistics.Create(swings, walls, inlines);

        return new Ratings
        {
            PassRating = pass * PassRating.LinearBonus(linearShare),
            TechRating = tech,
            Statistics = statistics,
            SwingData = swings,
            DodgeWalls = walls.Dodges,
            CrouchWalls = walls.Crouches,
            LinearPercentage = linearShare,
            PeakSustainedEBPM = SwingSpeed.PeakEbpm(red, blue),
            HitDistance = swings.Count > 0 ? swings.Average(s => s.HitDistance) : 0,
            HardSwingRatio = red.Count > 1 && blue.Count > 1 ? SwingDifficulty.HardSwingRatio(swings) : 0,
            MultiPercentage = swings.Count > 0 ? MapStatistics.MultiNoteShare(statistics, swings.Count) : 0,
        };
    }

    private static List<SwingData> CreateSwings(List<Cube> cubes, List<Bomb> bombs, List<Wall> walls, Modifiers modifiers)
    {
        var red = Hand(cubes, 0);
        var blue = Hand(cubes, 1);
        PreprocessNotes.Detect(red, bombs, isRightHand: false);
        PreprocessNotes.Detect(blue, bombs, isRightHand: true);

        if (ParityModel.Current != null)
        {
            ParityModel.Current.Predict(new ParityModelInput
            {
                Red = red,
                Blue = blue,
                Bombs = bombs ?? [],
                Walls = walls ?? [],
                Bpm = modifiers.BaseBpm,
                MapVersion = modifiers.MapVersion,
            });
        }
        else
        {
            ParityPredictor.Predict(red, false, bombs);
            ParityPredictor.Predict(blue, true, bombs);
        }

        return
        [
            .. SwingCreation.Create(red, isRightHand: false, modifiers),
            .. SwingCreation.Create(blue, isRightHand: true, modifiers),
        ];
    }

    // Empty when the hand has too few notes to be rated
    private static List<Cube> Hand(List<Cube> cubes, int type)
    {
        var hand = cubes.Where(c => c.Type == type).ToList();
        return hand.Count >= MinNotesPerHand ? hand : [];
    }

    // The red hand first for swings at the same time
    private static void SortByTime(List<SwingData> swings, Func<SwingData, float> time) => swings.Sort((a, b) =>
    {
        int order = time(a).CompareTo(time(b));
        return order != 0 ? order : a.Cubes[0].Type.CompareTo(b.Cubes[0].Type);
    });
}
