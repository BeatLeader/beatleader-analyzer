#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using static Analyzer.BeatmapScanner.Parity.HandFrame;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>A hand's swings and their rows of <see cref="SwingFeatures"/></summary>
internal sealed record HandRows(List<ParitySwing> Swings, float[][] Rows)
{
    private const int Dot = 8;

    public int[] HeadCuts { get; } = Swings.Select(s => s.Head.CutDirection).ToArray();
    public int[] TailCuts { get; } = Swings.Select(s => s.Tail.CutDirection).ToArray();
    public int Count => Rows.Length;

    public float this[int swing, string feature] => Rows[swing][SwingFeatures.Index[feature]];

    public bool IsHeadDot(int swing) => HeadCuts[swing] == Dot;
    public bool IsTailDot(int swing) => TailCuts[swing] == Dot;
}

/// <summary>
/// The model's inputs computed from the rows of the swings: pairs of swings, the whole hand, the whole map. They are in
/// float32 like in Python. Port of gbdt.py (angle_pair, hand_features, map_aggregates) and nn.py (physics) of
/// beatsaber-replays-ai-2's paritymodel.
/// </summary>
internal static class ContextFeatures
{
    public const int PairCount = 7, HandCount = 7, PhysicsCount = 5, MapCount = 16;

    private static readonly int[] UpCuts = [0, 4, 5], DownCuts = [1, 6, 7], SideCuts = [2, 3];

    /// <summary>The change of direction and position from the previous swing</summary>
    public static float[][] Pairs(HandRows hand)
    {
        var pairs = new float[hand.Count][];
        pairs[0] = new float[PairCount];
        for (int i = 1; i < hand.Count; i++)
        {
            float tailSin = hand[i - 1, "tail_sin"], tailCos = hand[i - 1, "tail_cos"];
            float headSin = hand[i, "head_sin"], headCos = hand[i, "head_cos"];
            pairs[i] =
            [
                tailCos * headCos + tailSin * headSin,
                tailSin * headCos - tailCos * headSin,
                hand[i - 1, "pre_cos"] * hand[i, "pre_cos"] + hand[i - 1, "pre_sin"] * hand[i, "pre_sin"],
                hand.TailCuts[i - 1] == hand.HeadCuts[i] && !hand.IsHeadDot(i) ? 1 : 0,
                hand[i, "head_x"] - hand[i - 1, "tail_x"],
                hand[i, "head_y"] - hand[i - 1, "tail_y"],
                hand.IsHeadDot(i) || hand.IsTailDot(i - 1) ? 1 : 0,
            ];
        }
        return pairs;
    }

    /// <summary>The hand's share of each kind of arrow, and the swing's place in its run of dots</summary>
    public static float[][] Hand(HandRows hand)
    {
        float[] shares = [CutShare(hand.Rows, UpCuts), CutShare(hand.Rows, DownCuts), CutShare(hand.Rows, SideCuts),
            NumpyMath.Mean(Column(hand.Rows, "pre_dot"))];
        var features = new float[hand.Count][];
        int runStart = 0, runEnd = 0;
        for (int i = 0; i < hand.Count; i++)
        {
            if (!hand.IsHeadDot(i))
            {
                features[i] = [.. shares, 0, 0, 0];
                continue;
            }
            if (i >= runEnd)
            {
                runStart = i;
                for (runEnd = i; runEnd < hand.Count && hand.IsHeadDot(runEnd);) runEnd++;
            }
            features[i] = [.. shares, (float)Math.Log(runEnd - runStart), (float)Math.Log(1 + (i - runStart)), (float)Math.Log(runEnd - i)];
        }
        return features;
    }

    /// <summary>What ParityCosts looks at: comfort of each parity, rotation with and without a reset, time for a reset</summary>
    public static float[][] Physics(HandRows hand)
    {
        const double forehandNeutral = 247.5, backhandNeutral = 67.5;
        double Angle(int swing, string end) => Mod360(ToDegrees(Math.Atan2(hand[swing, $"{end}_sin"], hand[swing, $"{end}_cos"])));
        static double Distance(double a, double b) => Math.Abs(Mod360(a - b + 180) - 180) / 180;

        var features = new float[hand.Count][];
        double previousTail = 0;
        for (int i = 0; i < hand.Count; i++)
        {
            double head = Angle(i, hand.IsHeadDot(i) ? "pre" : "head");
            double gap = Math.Max(hand[i, "gap_s"], 0.02);
            features[i] =
            [
                (float)Math.Pow(Distance(head, forehandNeutral), 2),
                (float)Math.Pow(Distance(head, backhandNeutral), 2),
                i > 0 ? (float)Math.Pow(Distance(previousTail, head), 3) : 0,
                i > 0 ? (float)Math.Pow(Distance(previousTail + 180, head), 3) : 0,
                (float)Math.Log(Math.Min(Math.Pow(0.2 / gap, 1.5), 100) + 0.01),
            ];
            previousTail = hand.IsTailDot(i) ? head : Angle(i, "tail");
        }
        return features;
    }

    /// <summary>Averages over both hands, which tell the style of the map</summary>
    public static float[] Map(List<HandRows> hands, string mapVersion)
    {
        var rows = hands.SelectMany(h => h.Rows).ToList();
        float Mean(string feature) => NumpyMath.Mean(Column(rows, feature));

        // Shares of the swings after which the arrow repeats, repeats with time to reset, and nearly repeats, without bombs
        double repeats = 0, slowRepeats = 0, sameDirection = 0, pairs = 0;
        foreach (var hand in hands)
        {
            var handPairs = Pairs(hand);
            for (int i = 1; i < hand.Count; i++)
            {
                pairs++;
                if (hand[i, "bombs"] != 0) continue;
                repeats += handPairs[i][3];
                if (hand[i, "gap_beats"] >= 1) slowRepeats += handPairs[i][3];
                if (handPairs[i][0] > 0.7) sameDirection++;
            }
        }
        pairs = Math.Max(pairs, 1);

        // The training data has the ends of the swings as float32
        double seconds = Math.Max(hands.Max(h => h.Swings.Max(s => (double)(float)s.EndSeconds)), 1.0);
        int version = mapVersion.Length > 0 && char.IsDigit(mapVersion[0]) ? mapVersion[0] - '0' : 2;

        return
        [
            Mean("gap_beats_log"), Mean("pre_dot"),
            NumpyMath.Mean(rows.Select(r => r[SwingFeatures.Index["head_cut_0"]] + r[SwingFeatures.Index["head_cut_1"]]).ToArray()),
            Mean("pattern"), (float)Column(rows, "bombs").Average(bombs => bombs > 0 ? 1.0 : 0.0), Mean("njs"), Mean("beat_s"), Mean("dens_all_1s"),
            (float)(repeats / pairs), (float)(slowRepeats / pairs), (float)(sameDirection / pairs),
            version, (float)Math.Log(rows.Count / seconds),
            CutShare(rows, UpCuts), CutShare(rows, DownCuts), CutShare(rows, SideCuts),
        ];
    }

    private static float[] Column(IReadOnlyList<float[]> rows, string feature)
    {
        int index = SwingFeatures.Index[feature];
        return rows.Select(r => r[index]).ToArray();
    }

    private static float CutShare(IReadOnlyList<float[]> rows, int[] cuts)
    {
        float sum = 0;
        foreach (int cut in cuts) sum += NumpyMath.Sum(Column(rows, $"head_cut_{cut}"));
        return sum / Math.Max(rows.Count, 1);
    }
}
