using Analyzer.BeatmapScanner.Data;
using Parser.Map.Difficulty.V3.Grid;
using System;
using System.Collections.Generic;
using System.Linq;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>
/// Predicts the parity of every swing of a hand, and so its resets, as the cheapest path through the swings (dynamic
/// programming over the two parities, see ParityCosts). Used for the hands that the parity model can't rate, and instead of
/// it when ParityModel.Current is null.
///
/// Players reset more on some maps than others, so it runs twice: a first pass finds out the style of the hand, the second
/// uses the costs of this style. On flow maps players almost only reset for bombs, mixed maps (often older ones) have some
/// resets anywhere, reset maps are played with resets for a big part.
/// </summary>
public static class ParityPredictor
{
    private static readonly ParityCosts FirstPassCosts = new();
    public static ParityCosts FlowCosts { get; } = new() { Extra = 3 };
    public static ParityCosts MixedCosts { get; } = new();
    public static ParityCosts ResetCosts { get; } = new() { Extra = -0.5 };

    /// <summary>Share of non-bomb resets of reset maps</summary>
    public static double ResetMapRate { get; set; } = 0.15;
    /// <summary>
    /// Mixed maps have at least this share of non-bomb resets, spaced out and mostly alone. The wrong predictions on flow
    /// maps come at the map's pace and in runs: one swing read the wrong way round flips its neighbours too.
    /// </summary>
    public static double MixedResetRate { get; set; } = 0.04;
    public static double MixedResetGapBeats { get; set; } = 1;
    public static double MixedResetRunShare { get; set; } = 0.5;

    /// <summary>Sets a setting by name, for experiments: ResetMapRate, flow.Extra, mixed.PairScale, reset.ResetTime...</summary>
    public static void Set(string name, double value)
    {
        var parts = name.Split('.');
        object target = parts.Length == 1 ? null : parts[0] switch
        {
            "flow" => FlowCosts,
            "mixed" => MixedCosts,
            "reset" => ResetCosts,
            _ => throw new ArgumentException(name),
        };
        var property = (target?.GetType() ?? typeof(ParityPredictor)).GetProperty(parts[^1]) ?? throw new ArgumentException(name);
        property.SetValue(target, value);
    }

    /// <summary>Sets Forehand and ParityErrors of one hand's cubes, preprocessed and in time order</summary>
    public static void Predict(List<Cube> cubes, bool isRightHand, List<Bomb> bombs = null)
    {
        foreach (var cube in cubes) cube.ParityDirection = cube.Direction;

        var groups = GroupBySwing(cubes);
        if (groups.Count < 2) return;

        var swings = groups.Select(g => new PredictedSwing(g[0], g[^1], g.Count > 1)).ToList();
        var bombResets = BombResets(swings, bombs);
        var forehand = CheapestPath(swings, isRightHand, FirstPassCosts, bombResets);

        var costs = StyleCosts(swings, forehand, bombResets);
        var expectedResets = costs == FlowCosts ? WithDownAfterDown(swings, bombResets) : bombResets;
        forehand = CheapestPath(swings, isRightHand, costs, expectedResets);

        for (int i = 0; i < groups.Count; i++)
        {
            foreach (var cube in groups[i])
            {
                cube.Forehand = forehand[i];
                cube.ParityErrors = i > 0 && forehand[i] == forehand[i - 1];
            }
        }
    }

    private static List<List<Cube>> GroupBySwing(List<Cube> cubes)
    {
        var groups = new List<List<Cube>>();
        foreach (var cube in cubes)
        {
            if (!cube.Pattern || cube.Head) groups.Add([cube]);
            else groups[^1].Add(cube);
        }
        return groups;
    }

    // Swings with a bomb since the previous one. Any bomb: players also reset for bombs that don't push their hand away.
    private static bool[] BombResets(List<PredictedSwing> swings, List<Bomb> bombs)
    {
        var times = (bombs ?? []).Select(b => b.Seconds).OrderBy(t => t).ToList();
        var resets = new bool[swings.Count];
        int next = 0;
        for (int i = 1; i < swings.Count; i++)
        {
            while (next < times.Count && times[next] <= swings[i - 1].Tail.Seconds) next++;
            resets[i] = swings[i].Head.BombAvoidance || (next < times.Count && times[next] <= swings[i].Head.Seconds);
        }
        return resets;
    }

    // Players reset on down after down even on flow maps
    private static bool[] WithDownAfterDown(List<PredictedSwing> swings, bool[] bombResets)
    {
        const int down = 1;
        return bombResets
            .Select((isBomb, i) => isBomb || (i > 0 && swings[i - 1].Tail.CutDirection == down && swings[i].Head.CutDirection == down))
            .ToArray();
    }

    private static ParityCosts StyleCosts(List<PredictedSwing> swings, bool[] forehand, bool[] bombResets)
    {
        var resets = Enumerable.Range(1, swings.Count - 1).Where(i => forehand[i] == forehand[i - 1] && !bombResets[i]).ToList();
        double rate = resets.Count / (double)(swings.Count - 1);
        if (rate >= ResetMapRate) return ResetCosts;
        if (rate < MixedResetRate) return FlowCosts;

        var gaps = resets.Select(i => swings[i].Head.BpmTime - swings[i - 1].Tail.BpmTime).OrderBy(gap => gap).ToList();
        int inRuns = resets.Where((swing, i) =>
            (i > 0 && swing - resets[i - 1] <= 2) || (i + 1 < resets.Count && resets[i + 1] - swing <= 2)).Count();
        bool isMixed = gaps[gaps.Count / 2] >= MixedResetGapBeats && inRuns < MixedResetRunShare * gaps.Count;
        return isMixed ? MixedCosts : FlowCosts;
    }

    // Whether each swing is a forehand, on the path with the lowest total cost
    private static bool[] CheapestPath(List<PredictedSwing> swings, bool isRightHand, ParityCosts costs, bool[] expectedResets)
    {
        const int backhand = 0, forehand = 1;
        // Cost of the cheapest path to a swing for each parity, and the parity of the swing before it on this path
        var total = new double[swings.Count, 2];
        var previousParity = new int[swings.Count, 2];

        // The first swing goes up with a backhand, anywhere else with a forehand
        bool startsUp = IsSameDir(swings[0].Head.Direction, 90);
        total[0, backhand] = startsUp ? 0 : double.PositiveInfinity;
        total[0, forehand] = startsUp ? double.PositiveInfinity : 0;

        for (int i = 1; i < swings.Count; i++)
        {
            for (int parity = backhand; parity <= forehand; parity++)
            {
                double CostAfter(int previous) => total[i - 1, previous]
                    + costs.Of(swings[i - 1], previous == forehand, swings[i], parity == forehand, isRightHand, expectedResets[i]);

                double afterBackhand = CostAfter(backhand), afterForehand = CostAfter(forehand);
                previousParity[i, parity] = afterForehand < afterBackhand ? forehand : backhand;
                total[i, parity] = Math.Min(afterBackhand, afterForehand);
            }
        }

        var isForehand = new bool[swings.Count];
        int best = total[swings.Count - 1, forehand] <= total[swings.Count - 1, backhand] ? forehand : backhand;
        for (int i = swings.Count - 1; i >= 0; i--)
        {
            isForehand[i] = best == forehand;
            best = previousParity[i, best];
        }
        return isForehand;
    }
}
