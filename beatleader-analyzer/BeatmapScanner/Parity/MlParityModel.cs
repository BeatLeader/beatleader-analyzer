#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Analyzer.BeatmapScanner.Algorithm;
using Analyzer.BeatmapScanner.Data;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>
/// Parity model trained on top players' replays, in paritymodel of beatsaber-replays-ai-2. A neural network that reads both
/// hands and gradient boosted trees score the swings, and ParityDecoder finds the parities. docs/parity-model.md tells more.
/// </summary>
public class MlParityModel : IParityModel
{
    private const int MaxCachedMaps = 4096;

    // A map is rated once per speed modifier, with the same inputs: the speed is applied after the parity
    private static readonly ConcurrentDictionary<string, ParityPrediction?[]> Cache = new();

    // Half of the forests tell the parity, the other half the resets
    private static readonly Lazy<List<GradientBoostedTrees>> Forests = new(() => GradientBoostedTrees.Load(Resource("parity_trees.gzbin")));
    private static IEnumerable<GradientBoostedTrees> ForehandForests => Forests.Value.Take(Forests.Value.Count / 2);
    private static IEnumerable<GradientBoostedTrees> ResetForests => Forests.Value.Skip(Forests.Value.Count / 2);

    /// <summary>Off to measure the model's speed</summary>
    public static bool UseCache { get; set; } = true;

    /// <summary>
    /// Research only (Benchmark parityoracle): changes a hand's prediction (hand 0 left, 1 right) before it's applied, to
    /// rate a map with the players' own swings. Null in production.
    /// </summary>
    public static Func<int, ParityPrediction, ParityPrediction>? Adjust { get; set; }

    public void Predict(ParityModelInput input)
    {
        List<Cube>[] hands = [input.Red, input.Blue];
        foreach (var cube in hands.SelectMany(cubes => cubes)) cube.ParityDirection = cube.Direction;

        var predictions = PredictCached(new ParityModelInput
        {
            Red = input.Red,
            Blue = input.Blue,
            Bombs = input.Bombs,
            Walls = GridWalls.Select(input.Walls),
            Bpm = input.Bpm,
            MapVersion = input.MapVersion,
        });
        for (int hand = 0; hand < 2; hand++)
        {
            if (predictions[hand] is ParityPrediction prediction)
                Apply(Adjust?.Invoke(hand, prediction) ?? prediction, hands[hand], new HandFrame(IsMirrored: hand == 0));
            else ParityPredictor.Predict(hands[hand], isRightHand: hand == 1, input.Bombs);
        }
    }

    /// <summary>Evaluates the left and right hand, null for a hand with fewer than 2 swings. Doesn't change the cubes.</summary>
    public static ParityEvaluation?[] Evaluate(ParityModelInput input)
    {
        var hands = ParityFeatures.Build(input);
        var present = hands.OfType<ParityInputs>().ToList();
        if (present.Count == 0) return [null, null];

        // A map with one hand gives it twice
        var (first, last) = ParityNetwork.Run(present[0].Network, present[^1].Network);
        return hands.Select(hand => hand == null ? null : Evaluate(hand, hand == present[0] ? first : last)).ToArray();
    }

    internal static byte[] Resource(string name)
    {
        using var stream = typeof(MlParityModel).Assembly.GetManifestResourceStream($"Analyzer.Parity.{name}")
            ?? throw new FileNotFoundException($"Embedded resource Analyzer.Parity.{name} not found");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static ParityEvaluation Evaluate(ParityInputs hand, NetworkScores scores)
    {
        var treeForehand = MeanLogits(ForehandForests, hand.Trees);
        var treeReset = MeanLogits(ResetForests, hand.Trees);
        return new ParityEvaluation(hand, scores, treeForehand, treeReset, ParityDecoder.Decode(scores, treeForehand, treeReset));
    }

    private static ParityPrediction?[] PredictCached(ParityModelInput input)
    {
        ParityPrediction?[] PredictMap() => Evaluate(input).Select(hand => hand?.Prediction).ToArray();
        if (!UseCache) return PredictMap();

        string key = CacheKey(input);
        if (!Cache.TryGetValue(key, out var predictions))
        {
            predictions = PredictMap();
            if (Cache.Count >= MaxCachedMaps) Cache.Clear();
            Cache[key] = predictions;
        }
        return predictions;
    }

    private static double[] MeanLogits(IEnumerable<GradientBoostedTrees> forests, float[][] rows)
    {
        var logits = forests.Select(forest => forest.Logits(rows)).ToList();
        return Enumerable.Range(0, rows.Length).Select(row => logits.Sum(forest => forest[row]) / logits.Count).ToArray();
    }

    private static void Apply(ParityPrediction prediction, List<Cube> cubes, HandFrame frame)
    {
        // Grouped again: the prediction can come from another rating of the map
        var swings = ParitySwing.Group(cubes);
        for (int i = 0; i < swings.Count; i++)
        {
            bool isReset = i > 0 && prediction.Forehand[i] == prediction.Forehand[i - 1] && !prediction.MergedWithPrevious[i];
            foreach (var cube in swings[i].Cubes)
            {
                cube.Forehand = prediction.Forehand[i];
                cube.ParityErrors = isReset;
                cube.ModelDirection = frame.Angle(prediction.Direction[i]);
            }
        }
        MergeSwings(swings, prediction.MergedWithPrevious, cubes);
    }

    // Players hit a merged swing together with the previous one: they become one swing
    private static void MergeSwings(List<ParitySwing> swings, bool[] mergedWithPrevious, List<Cube> cubes)
    {
        if (!mergedWithPrevious.Contains(true)) return;

        var position = cubes.Select((cube, i) => (cube, i)).ToDictionary(p => p.cube, p => p.i);
        for (int start = 0, end; start < swings.Count; start = end)
        {
            for (end = start + 1; end < swings.Count && mergedWithPrevious[end];) end++;
            if (end == start + 1) continue;

            var merged = swings.GetRange(start, end - start).SelectMany(s => s.Cubes).OrderBy(c => position[c]).ToList();
            foreach (var cube in merged)
            {
                cube.Pattern = true;
                cube.Head = cube == merged[0];
                cube.Tail = cube == merged[^1];
            }
        }
    }

    // Everything the features depend on
    private static string CacheKey(ParityModelInput input)
    {
        using var memory = new MemoryStream();
        using var writer = new BinaryWriter(memory, Encoding.UTF8);
        writer.Write(input.MapVersion ?? "");
        writer.Write(input.Bpm);
        foreach (var cubes in new[] { input.Red, input.Blue })
        {
            writer.Write(cubes.Count);
            foreach (var cube in cubes)
            {
                foreach (float value in new[] { cube.Seconds, cube.BpmTime, cube.JsonTime }) writer.Write(value);
                writer.Write(cube.Direction);
                foreach (int value in new[] { cube.X, cube.Y, cube.CutDirection, cube.TailLine, cube.TailLayer }) writer.Write(value);
                foreach (bool value in new[] { cube.Head, cube.Pattern, cube.Tail, cube.Chain, cube.BombAvoidance }) writer.Write(value);
            }
        }
        writer.Write(input.Bombs.Count);
        foreach (var bomb in input.Bombs)
        {
            writer.Write(bomb.Seconds);
            writer.Write(bomb.x);
            writer.Write(bomb.y);
        }
        writer.Write(input.Walls.Count);
        foreach (var wall in input.Walls)
        {
            writer.Write(wall.Seconds);
            writer.Write(wall.DurationInSeconds);
            foreach (int value in new[] { wall.x, wall.y, wall.Width }) writer.Write(value);
        }
        writer.Flush();
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(memory.ToArray()));
    }
}
