#nullable enable
using System.Collections.Generic;
using System.Linq;
using Analyzer.BeatmapScanner.Algorithm;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>The inputs of the neural network and of the trees for a hand, one row per swing</summary>
public record ParityInputs(List<ParitySwing> Swings, float[][] Network, float[][] Trees);

/// <summary>
/// The parity model's inputs. They have to be the same as in beatsaber-replays-ai-2's paritymodel, which trains the model:
/// Benchmark's parityml-verify compares them.
/// </summary>
public static class ParityFeatures
{
    // The trees see one swing at a time, so they also get these features of the swings around it
    private static readonly int[] Neighbours = [-2, -1, 1, 2];
    private static readonly int[] NeighbourFeatures = new[]
    {
        "head_x", "head_y", "tail_x", "tail_y", "head_sin", "head_cos", "tail_sin", "tail_cos", "pre_sin", "pre_cos", "pre_dot", "pattern",
        "notes_log", "gap_s_log", "gap_beats_log", "bombs", "bomb_avoid", "other_dt", "other_same_time",
    }.Select(name => SwingFeatures.Index[name]).ToArray();

    /// <summary>Names of the first inputs of both models</summary>
    public static IReadOnlyList<string> SwingNames => SwingFeatures.Names;

    public static int NetworkInputCount =>
        SwingFeatures.Names.Length + ContextFeatures.PairCount + ContextFeatures.HandCount + ContextFeatures.PhysicsCount + ContextFeatures.MapCount;

    /// <summary>Inputs of the left and right hand, null for a hand with fewer than 2 swings</summary>
    public static ParityInputs?[] Build(ParityModelInput input)
    {
        var features = new SwingFeatures(input);
        var hands = Enumerable.Range(0, 2)
            .Select(hand => features.Swings(hand).Count >= 2 ? new HandRows(features.Swings(hand), features.Rows(hand)) : null)
            .ToArray();
        var present = hands.OfType<HandRows>().ToList();
        if (present.Count == 0) return [null, null];

        var map = ContextFeatures.Map(present, input.MapVersion ?? "");
        return hands.Select(hand => hand == null ? null : Build(hand, map)).ToArray();
    }

    private static ParityInputs Build(HandRows hand, float[] map)
    {
        var pairs = ContextFeatures.Pairs(hand);
        var context = ContextFeatures.Hand(hand);
        var physics = ContextFeatures.Physics(hand);

        var network = new float[hand.Count][];
        var trees = new float[hand.Count][];
        for (int i = 0; i < hand.Count; i++)
        {
            network[i] = [.. hand.Rows[i], .. pairs[i], .. context[i], .. physics[i], .. map];
            trees[i] = [.. hand.Rows[i], .. Neighbours.SelectMany(offset => Neighbour(hand, i + offset)), .. pairs[i], .. context[i], .. map];
        }
        return new ParityInputs(hand.Swings, network, trees);
    }

    // The features, then whether the swing exists
    private static IEnumerable<float> Neighbour(HandRows hand, int swing) => swing >= 0 && swing < hand.Count
        ? NeighbourFeatures.Select(feature => hand.Rows[swing][feature]).Append(1)
        : new float[NeighbourFeatures.Length + 1];
}
