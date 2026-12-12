#nullable enable
using Analyzer.BeatmapScanner.Algorithm;
using Analyzer.BeatmapScanner.Parity;
using beatleader_analyzer;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Benchmark;

/// <summary>
/// Compares the parity model with the Python one on the reference maps of production.py (beatsaber-replays-ai-2,
/// paritymodel): inputs, scores and decoded parities.
/// </summary>
internal static class ParityModelCheck
{
    private record Reference([property: JsonPropertyName("maps")] List<ReferenceMap> Maps);

    private record ReferenceMap([property: JsonPropertyName("id")] string Id, [property: JsonPropertyName("hands")] ReferenceHand?[] Hands);

    private record ReferenceHand(
        [property: JsonPropertyName("nn_in")] double[][] NetworkInputs,
        [property: JsonPropertyName("tree_in")] double[][] TreeInputs,
        [property: JsonPropertyName("unary")] double[][] ParityScores,
        [property: JsonPropertyName("stay")] double[] Keep,
        [property: JsonPropertyName("merge")] double[] Merge,
        [property: JsonPropertyName("tree_fh")] double[] TreeForehand,
        [property: JsonPropertyName("tree_reset")] double[] TreeReset,
        [property: JsonPropertyName("parity")] double[] Parity,
        [property: JsonPropertyName("merged")] double[] Merged,
        [property: JsonPropertyName("direction")] double[] Direction);

    // Evaluates the model with the details, in place of the analyzer's parity
    private sealed class ModelProbe : IParityModel
    {
        public ParityEvaluation?[]? Evaluations { get; private set; }

        public void Predict(ParityModelInput input) => Evaluations = MlParityModel.Evaluate(input);
    }

    private sealed class LargestDifference(string name)
    {
        private double largest;
        private string where = "";
        private int different;
        private int count;

        public void Add(double reference, double value, Func<string> location)
        {
            count++;
            if (reference == value) return;
            different++;
            double difference = Math.Abs(reference - value);
            if (difference <= largest) return;
            largest = difference;
            where = $"{location()}: reference {reference:G9}, C# {value:G9}";
        }

        public void Print() => Console.WriteLine($"  {name,-16} {different} of {count} differ, by {largest:G4} at most{(where == "" ? "" : $" ({where})")}");
    }

    public static async Task Run(string referencePath, string mapFolder, MapCache maps)
    {
        var networkInputs = new LargestDifference("network inputs");
        var treeInputs = new LargestDifference("tree inputs");
        var networkScores = new LargestDifference("network scores");
        var treeScores = new LargestDifference("tree scores");
        var parities = new LargestDifference("parities");
        var merges = new LargestDifference("merges");
        var directions = new LargestDifference("directions");

        foreach (var map in ParityMapFile.ReadGzip<Reference>(referencePath).Maps)
        {
            var evaluations = await Evaluate(Path.Combine(mapFolder, $"{map.Id}.json.gz"), maps);
            for (int hand = 0; hand < 2; hand++)
            {
                var reference = map.Hands[hand];
                var evaluation = evaluations?[hand];
                if (reference == null && evaluation == null) continue;
                if (reference == null || evaluation == null || reference.Keep.Length != evaluation.Scores.Keep.Length)
                {
                    Console.WriteLine($"{map.Id} hand {hand}: {evaluation?.Scores.Keep.Length ?? 0} swings, reference {reference?.Keep.Length ?? 0}");
                    continue;
                }

                CompareRows(networkInputs, reference.NetworkInputs, evaluation.Inputs.Network);
                CompareRows(treeInputs, reference.TreeInputs, evaluation.Inputs.Trees);
                for (int i = 0; i < reference.Keep.Length; i++)
                {
                    int swing = i;
                    string Location() => $"{map.Id} hand {hand} swing {swing}";
                    var (scores, prediction) = (evaluation.Scores, evaluation.Prediction);
                    networkScores.Add(reference.ParityScores[i][0], scores.Backhand[i], Location);
                    networkScores.Add(reference.ParityScores[i][1], scores.Forehand[i], Location);
                    networkScores.Add(reference.Keep[i], scores.Keep[i], Location);
                    networkScores.Add(reference.Merge[i], scores.Merge[i], Location);
                    treeScores.Add(reference.TreeForehand[i], evaluation.TreeForehand[i], Location);
                    treeScores.Add(reference.TreeReset[i], evaluation.TreeReset[i], Location);
                    parities.Add(reference.Parity[i], prediction.Forehand[i] ? 1 : 0, Location);
                    merges.Add(reference.Merged[i], prediction.MergedWithPrevious[i] ? 1 : 0, Location);
                    double turn = ((reference.Direction[i] - prediction.Direction[i]) % 360 + 540) % 360 - 180;
                    directions.Add(0, turn, Location);
                }

                void CompareRows(LargestDifference difference, double[][] expected, float[][] actual)
                {
                    for (int i = 0; i < expected.Length; i++)
                    {
                        for (int column = 0; column < expected[i].Length; column++)
                        {
                            var (swing, input) = (i, column);
                            difference.Add((float)expected[i][column], actual[i][column], () => $"{map.Id} hand {hand} swing {swing} {InputName(input)}");
                        }
                    }
                }
            }
        }

        foreach (var difference in new[] { networkInputs, treeInputs, networkScores, treeScores, parities, merges, directions }) difference.Print();
    }

    private static async Task<ParityEvaluation?[]?> Evaluate(string mapPath, MapCache maps)
    {
        var file = ParityMapFile.Read(mapPath);
        if (await maps.Load(file.Hash, file.Mode, file.Difficulty) is not CachedMap map) return null;

        var probe = new ModelProbe();
        ParityModel.Current = probe;
        new Analyze().GetRating(map.Data, map.Mode, map.Difficulty, map.Bpm);
        return probe.Evaluations;
    }

    private static string InputName(int column) =>
        column < ParityFeatures.SwingNames.Count ? ParityFeatures.SwingNames[column] : $"input {column}";
}
