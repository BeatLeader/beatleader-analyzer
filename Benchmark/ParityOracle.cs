#nullable enable
using Analyzer.BeatmapScanner.Algorithm;
using Analyzer.BeatmapScanner.Parity;
using beatleader_analyzer;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Benchmark;

/// <summary>
/// How much the parity model's remaining errors change the ratings: rates maps with the model, and with the players' own
/// parity, directions and merged swings in its place (labels exported from beatsaber-replays-ai-2's dataset, one swing per
/// Analyzer swing, right hand frame), where the players agree. Writes one row per map and variant.
/// </summary>
internal static class ParityOracle
{
    private record Labels([property: JsonPropertyName("maps")] List<LabelMap> Maps);

    private record LabelMap([property: JsonPropertyName("id")] string Id, [property: JsonPropertyName("hands")] LabelHand?[] Hands);

    private record LabelHand(
        [property: JsonPropertyName("parity")] int[] Parity,
        [property: JsonPropertyName("direction")] double?[] Direction,
        [property: JsonPropertyName("cont")] int[] Continued);

    [Flags]
    private enum Use { None = 0, Parity = 1, Direction = 2, Merge = 4, Noise = 8, BigNoise = 16 }

    private static readonly (string Name, Use Use)[] Variants =
    [
        ("model", Use.None), ("parity", Use.Parity), ("direction", Use.Direction), ("merge", Use.Merge),
        ("players", Use.Parity | Use.Direction | Use.Merge),
        // The model's directions with random noise as large as the players' labels' own (about 2.2 degrees mean), and 5:
        // how much tech rises from noise alone
        ("noise", Use.Noise), ("bignoise", Use.BigNoise),
    ];

    // Gaussian sigma of a mean absolute error: mean |x| = sigma sqrt(2 / pi)
    private const double NoiseSigma = 2.17 / 0.7979, BigNoiseSigma = 5.0 / 0.7979;

    [ThreadStatic] private static LabelMap? current;
    [ThreadStatic] private static Use use;

    public static async Task Run(string labelsPath, string mapFolder, string output, MapCache cache)
    {
        var labels = ParityMapFile.ReadGzip<Labels>(labelsPath).Maps;
        var maps = new List<(LabelMap Labels, CachedMap Map)>();
        foreach (var map in labels)
        {
            var file = ParityMapFile.Read(Path.Combine(mapFolder, $"{map.Id}.json.gz"));
            if (await cache.Load(file.Hash, file.Mode, file.Difficulty) is CachedMap cached) maps.Add((map, cached));
        }
        Console.WriteLine($"{maps.Count} of {labels.Count} maps");

        var rows = new List<string> { "id,variant,pass,tech,multi,linear" };
        var mismatched = 0;
        MlParityModel.Adjust = (hand, prediction) => current?.Hands[hand] is LabelHand labelled ? Replace(prediction, labelled, use, ref mismatched) : prediction;
        ParityModel.Current = null;
        Rate("dp", Use.None);
        ParityModel.Current = new MlParityModel();
        foreach (var (name, variant) in Variants) Rate(name, variant);
        MlParityModel.Adjust = null;

        File.WriteAllLines(output, rows);
        Console.WriteLine($"{output}: {rows.Count - 1} rows, {mismatched} hands with another swing count than the labels (left as the model's)");

        void Rate(string name, Use variant)
        {
            var results = new string[maps.Count];
            Parallel.For(0, maps.Count, i =>
            {
                (current, use) = (maps[i].Labels, variant);
                var r = new Analyze().GetRating(maps[i].Map.Data, maps[i].Map.Mode, maps[i].Map.Difficulty, maps[i].Map.Bpm);
                results[i] = string.Join(',', maps[i].Labels.Id, name,
                    F(r.PassRating), F(r.TechRating), F(r.MultiPercentage), F(r.LinearPercentage));
                current = null;
            });
            rows.AddRange(results);
            Console.WriteLine($"  {name} done");
        }
    }

    private static string F(double value) => value.ToString("G9", CultureInfo.InvariantCulture);

    private static ParityPrediction Replace(ParityPrediction model, LabelHand players, Use variant, ref int mismatched)
    {
        int count = model.Forehand.Length;
        if (players.Parity.Length != count)
        {
            Interlocked.Increment(ref mismatched);
            return model;
        }
        var forehand = (bool[])model.Forehand.Clone();
        var direction = (double[])model.Direction.Clone();
        var merged = (bool[])model.MergedWithPrevious.Clone();
        for (int i = 0; i < count; i++)
        {
            bool known = players.Parity[i] >= 0;
            bool flipped = known && (players.Parity[i] == 1) != forehand[i];
            if (variant.HasFlag(Use.Parity) && flipped)
            {
                forehand[i] = players.Parity[i] == 1;
                // The model's direction is for its own parity: the players' one, else turned round
                direction[i] = players.Direction[i] ?? (direction[i] + 180) % 360;
            }
            // Directions only where the players' parity is the one used, else they don't fit the swing
            if (variant.HasFlag(Use.Direction) && players.Direction[i] is double d && known && (players.Parity[i] == 1) == forehand[i])
                direction[i] = d;
        }
        if (variant.HasFlag(Use.Noise) || variant.HasFlag(Use.BigNoise))
        {
            double sigma = variant.HasFlag(Use.Noise) ? NoiseSigma : BigNoiseSigma;
            var random = new Random(count * 7919 + players.Parity.Sum());
            for (int i = 0; i < count; i++)
            {
                double gaussian = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
                direction[i] = (direction[i] + sigma * gaussian + 360) % 360;
            }
        }
        if (variant.HasFlag(Use.Merge))
        {
            for (int i = 1; i < count; i++)
                if (players.Continued[i] >= 0) merged[i] = players.Continued[i] == 1;
        }
        // A merged swing keeps the previous one's parity (ParityDecoder)
        for (int i = 0; i < count; i++) merged[i] = merged[i] && i > 0 && forehand[i] == forehand[i - 1];
        return new ParityPrediction(forehand, merged, direction);
    }
}
