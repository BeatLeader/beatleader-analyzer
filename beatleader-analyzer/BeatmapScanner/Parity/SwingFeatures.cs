#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Analyzer.BeatmapScanner.Algorithm;
using Analyzer.BeatmapScanner.Data;
using Parser.Map.Difficulty.V3.Grid;
using static Analyzer.BeatmapScanner.Parity.HandFrame;
using static Analyzer.BeatmapScanner.Parity.ParitySwing;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>
/// The model's inputs that describe one swing: its notes, the time around it, the other hand, bombs and walls. Port of
/// dataset.py (build) of beatsaber-replays-ai-2's paritymodel. The NJS is left out on purpose: the same notes are the same swings
/// at any NJS.
/// </summary>
internal sealed class SwingFeatures
{
    private const int Dot = 8;
    private static readonly double[] CutAngle = [90, 270, 180, 0, 135, 45, 225, 315, double.NaN];
    // Longest time taken into account between two swings: the first and last swings of the map get it
    private const double MaxGapSeconds = 4;
    private const double MaxGapBeats = 8;

    public static readonly string[] Names =
    [
        "head_x", "head_y", "tail_x", "tail_y",
        "head_cut_0", "head_cut_1", "head_cut_2", "head_cut_3", "head_cut_4", "head_cut_5", "head_cut_6", "head_cut_7", "head_cut_8",
        "tail_cut_0", "tail_cut_1", "tail_cut_2", "tail_cut_3", "tail_cut_4", "tail_cut_5", "tail_cut_6", "tail_cut_7", "tail_cut_8",
        "head_sin", "head_cos", "tail_sin", "tail_cos", "pre_sin", "pre_cos", "pre_dot",
        "notes_log", "pattern", "chain", "chain_dx", "chain_dy", "duration",
        "gap_s", "gap_beats", "gap_s_log", "gap_beats_log", "next_gap_s_log", "head_gap_s_log",
        "beat_s",
        "other_dt", "other_x", "other_y", "other_sin", "other_cos", "other_dot", "other_same_time", "other_gap_log",
        "bombs", "bombs_side", "bomb_dx", "bomb_dy", "bomb_above", "bomb_below", "bomb_avoid",
        "walls", "wall_crouch", "wall_dx",
        "dens_1s", "dens_4s", "dens_all_1s", "pos",
        "bomb_exit_side", "bomb_entry_side", "bomb_path", "bomb_above_tail", "bomb_below_tail", "bomb_above_head",
        "bomb_below_head", "bomb_time_frac",
    ];
    public static readonly Dictionary<string, int> Index = Names.Select((name, i) => (name, i)).ToDictionary(p => p.name, p => p.i);

    private readonly List<ParitySwing>[] hands;
    private readonly TimedItems<(double Time, double X, double Y)> bombs;
    private readonly TimedItems<(double Time, double Duration, double X, double Y, double Width)> walls;
    private readonly double longestWall;
    private readonly TimedItems<double>[] handTimes;
    private readonly TimedItems<double> allTimes;
    private readonly double beatSeconds;
    private readonly double mapSeconds;

    public SwingFeatures(ParityModelInput input)
    {
        hands = [Group(input.Red), Group(input.Blue)];
        bombs = new(input.Bombs.OrderBy(b => b.BpmTime).Select(b => (Round(b.Seconds), (double)b.x, (double)b.y)), b => b.Item1);
        var wallRows = input.Walls.OrderBy(w => w.BpmTime)
            .Select(w => (Time: Round(w.Seconds), Duration: Round(w.DurationInSeconds), X: (double)w.x, Y: (double)w.y, Width: (double)w.Width)).ToList();
        walls = new(wallRows, w => w.Time);
        longestWall = wallRows.Select(w => w.Duration).DefaultIfEmpty(0).Max();

        handTimes = hands.Select(swings => new TimedItems<double>(swings.Select(s => s.StartSeconds), t => t)).ToArray();
        allTimes = new(hands.SelectMany(swings => swings.Select(s => s.StartSeconds)), t => t);
        mapSeconds = input.Red.Concat(input.Blue).Select(c => Round(c.Seconds)).Append(1.0).Max();
        beatSeconds = BeatSeconds(input.Bpm);
    }

    public List<ParitySwing> Swings(int hand) => hands[hand];

    /// <summary>One row per swing of the hand, in the order of <see cref="Names"/></summary>
    public float[][] Rows(int hand) => Enumerable.Range(0, hands[hand].Count).Select(i => Row(hand, i)).ToArray();

    // From the sliders when there are some: the beats in the file don't include the BPM changes
    private double BeatSeconds(float bpm)
    {
        var lengths = hands.SelectMany(swings => swings).Where(s => s.EndBeat - s.StartBeat > 0.05)
            .Select(s => (s.EndSeconds - s.StartSeconds) / (s.EndBeat - s.StartBeat)).OrderBy(v => v).ToList();
        if (lengths.Count == 0) return 60.0 / bpm;
        int middle = lengths.Count / 2;
        return lengths.Count % 2 == 1 ? lengths[middle] : (lengths[middle - 1] + lengths[middle]) / 2;
    }

    private float[] Row(int hand, int index)
    {
        var row = new FeatureRow();
        var frame = new HandFrame(IsMirrored: hand == 0);
        var swing = hands[hand][index];
        var previous = index > 0 ? hands[hand][index - 1] : null;
        var next = index + 1 < hands[hand].Count ? hands[hand][index + 1] : null;

        AddNotes(row, swing, frame);
        AddTiming(row, swing, previous, next);
        AddOtherHand(row, swing, hands[1 - hand], frame);
        AddBombs(row, swing, previous, frame);
        AddWalls(row, swing, frame);

        row["beat_s"] = beatSeconds;
        row["dens_1s"] = handTimes[hand].CountNear(swing.StartSeconds, 0.5);
        row["dens_4s"] = handTimes[hand].CountNear(swing.StartSeconds, 2) / 4.0;
        row["dens_all_1s"] = allTimes.CountNear(swing.StartSeconds, 0.5);
        row["pos"] = swing.StartSeconds / mapSeconds;
        return row.ToFloats();
    }

    private static void AddNotes(FeatureRow row, ParitySwing swing, HandFrame frame)
    {
        Cube head = swing.Head, tail = swing.Tail;
        row["head_x"] = frame.Column(head.X) / 3;
        row["head_y"] = head.Y / 2.0;
        row["tail_x"] = frame.Column(tail.X) / 3;
        row["tail_y"] = tail.Y / 2.0;

        int headCut = frame.Cut(head.CutDirection), tailCut = frame.Cut(tail.CutDirection);
        row[$"head_cut_{headCut}"] = 1;
        row[$"tail_cut_{tailCut}"] = 1;
        if (headCut != Dot) row.SetAngle("head_sin", "head_cos", CutAngle[headCut]);
        if (tailCut != Dot) row.SetAngle("tail_sin", "tail_cos", CutAngle[tailCut]);
        if (swing.Direction >= 0) row.SetAngle("pre_sin", "pre_cos", frame.Angle(swing.Direction));
        row["pre_dot"] = headCut == Dot ? 1 : 0;

        row["notes_log"] = Math.Log(swing.Cubes.Count);
        row["pattern"] = swing.Cubes.Count > 1 ? 1 : 0;
        row["duration"] = Math.Min(swing.EndSeconds - swing.StartSeconds, 2);
        if (head.Chain)
        {
            row["chain"] = 1;
            row["chain_dx"] = frame.ColumnDistance(head.TailLine - head.X) / 3;
            row["chain_dy"] = (head.TailLayer - head.Y) / 2.0;
        }
    }

    private static void AddTiming(FeatureRow row, ParitySwing swing, ParitySwing? previous, ParitySwing? next)
    {
        if (previous == null)
        {
            row["gap_s"] = MaxGapSeconds;
            row["gap_beats"] = MaxGapBeats;
            row["gap_s_log"] = Math.Log(MaxGapSeconds);
            row["gap_beats_log"] = Math.Log(MaxGapBeats);
            row["head_gap_s_log"] = Math.Log(MaxGapSeconds);
        }
        else
        {
            double seconds = Math.Max(swing.StartSeconds - previous.EndSeconds, 0);
            double beats = Math.Max(swing.StartBeat - previous.EndBeat, 0);
            row["gap_s"] = Math.Min(seconds, MaxGapSeconds);
            row["gap_beats"] = Math.Min(beats, MaxGapBeats);
            row["gap_s_log"] = LogSeconds(seconds);
            row["gap_beats_log"] = Math.Log(beats + 0.05);
            row["head_gap_s_log"] = LogSeconds(Math.Max(swing.StartSeconds - previous.StartSeconds, 0));
        }
        row["next_gap_s_log"] = next == null ? Math.Log(MaxGapSeconds) : LogSeconds(Math.Max(next.StartSeconds - swing.EndSeconds, 0));
    }

    // The other hand's closest swing
    private static void AddOtherHand(FeatureRow row, ParitySwing swing, List<ParitySwing> otherHand, HandFrame frame)
    {
        if (otherHand.Count == 0)
        {
            row["other_dt"] = 1;
            row["other_gap_log"] = Math.Log(MaxGapSeconds);
            return;
        }

        double Gap(ParitySwing other) => Math.Abs(other.StartSeconds - swing.StartSeconds);
        var closest = otherHand.Aggregate((best, other) => Gap(other) < Gap(best) ? other : best);
        row["other_dt"] = Math.Clamp(closest.StartSeconds - swing.StartSeconds, -1, 1);
        row["other_same_time"] = Gap(closest) < 0.02 ? 1 : 0;
        row["other_gap_log"] = LogSeconds(Gap(closest));
        row["other_x"] = frame.Column(closest.Head.X) / 3;
        row["other_y"] = closest.Head.Y / 2.0;
        int cut = frame.Cut(closest.Head.CutDirection);
        if (cut == Dot) row["other_dot"] = 1;
        else row.SetAngle("other_sin", "other_cos", CutAngle[cut]);
    }

    private void AddBombs(FeatureRow row, ParitySwing swing, ParitySwing? previous, HandFrame frame)
    {
        row["bomb_avoid"] = swing.AvoidsBombs ? 1 : 0;

        const double sameTime = 1e-4;
        double from = previous?.EndSeconds ?? swing.StartSeconds - 1;
        var between = bombs.Between(from, swing.StartSeconds)
            .Where(b => b.Time > from + sameTime && b.Time < swing.StartSeconds - sameTime)
            .Select(b => (b.Time, X: frame.Column(b.X), b.Y)).ToList();
        if (between.Count == 0) return;

        double headX = frame.Column(swing.Head.X), headY = swing.Head.Y;
        double ToHead((double Time, double X, double Y) bomb) => Distance(bomb.X - headX, bomb.Y - headY);
        var closest = between.Aggregate((best, bomb) => ToHead(bomb) < ToHead(best) ? bomb : best);
        row["bombs"] = LogCount(between.Count);
        row["bombs_side"] = LogCount(between.Count(b => b.X >= 1));
        row["bomb_dx"] = (closest.X - headX) / 3;
        row["bomb_dy"] = (closest.Y - headY) / 2;
        row["bomb_above"] = between.Any(b => b.Y > headY) ? 1 : 0;
        row["bomb_below"] = between.Any(b => b.Y < headY) ? 1 : 0;
        if (previous == null) return;

        // Bombs around the path of the hand: after the previous swing, before this one, and on the way
        const double near = 1.5, onSide = 0.2, onPath = 0.75;
        double tailX = frame.Column(previous.Tail.X), tailY = previous.Tail.Y;
        if (SwingAngle(previous.Tail.CutDirection, previous.Direction, frame) is double exitAngle)
        {
            double x = Math.Cos(ToRadians(exitAngle)), y = Math.Sin(ToRadians(exitAngle));
            row["bomb_exit_side"] = LogCount(between.Count(b =>
                Distance(b.X - tailX, b.Y - tailY) <= near && (b.X - tailX) * x + (b.Y - tailY) * y > onSide));
        }
        if (SwingAngle(swing.Head.CutDirection, swing.Direction, frame) is double entryAngle)
        {
            double x = Math.Cos(ToRadians(entryAngle)), y = Math.Sin(ToRadians(entryAngle));
            row["bomb_entry_side"] = LogCount(between.Count(b => ToHead(b) <= near && (b.X - headX) * x + (b.Y - headY) * y < -onSide));
        }

        double pathX = headX - tailX, pathY = headY - tailY, pathSquared = pathX * pathX + pathY * pathY;
        row["bomb_path"] = LogCount(between.Count(b =>
        {
            double along = pathSquared > 1e-6 ? Math.Clamp(((b.X - tailX) * pathX + (b.Y - tailY) * pathY) / pathSquared, 0, 1) : 0;
            return Distance(b.X - (tailX + along * pathX), b.Y - (tailY + along * pathY)) <= onPath;
        }));
        row["bomb_above_tail"] = LogCount(between.Count(b => Math.Abs(b.X - tailX) <= 1 && b.Y > tailY));
        row["bomb_below_tail"] = LogCount(between.Count(b => Math.Abs(b.X - tailX) <= 1 && b.Y < tailY));
        row["bomb_above_head"] = LogCount(between.Count(b => Math.Abs(b.X - headX) <= 1 && b.Y > headY));
        row["bomb_below_head"] = LogCount(between.Count(b => Math.Abs(b.X - headX) <= 1 && b.Y < headY));
        double gap = swing.StartSeconds - previous.EndSeconds;
        if (gap > 1e-4) row["bomb_time_frac"] = between.Average(b => (b.Time - previous.EndSeconds) / gap);
    }

    // Walls around the player at the time of the swing
    private void AddWalls(FeatureRow row, ParitySwing swing, HandFrame frame)
    {
        var active = walls.Between(swing.StartSeconds - longestWall - 0.01, swing.StartSeconds)
            .Where(w => w.Time + w.Duration >= swing.StartSeconds).ToList();
        if (active.Count == 0) return;

        row["walls"] = LogCount(active.Count);
        row["wall_crouch"] = active.Any(w => w.Y >= 2 && w.Width >= 3) ? 1 : 0;
        row["wall_dx"] = (active.Average(w => frame.Column(w.X + w.Width / 2 - 0.5)) - 1.5) / 3;
    }

    // Angle of an arrow, or the estimated one of a dot; null when unknown
    private static double? SwingAngle(int cut, double direction, HandFrame frame)
    {
        int frameCut = frame.Cut(cut);
        if (frameCut != Dot) return CutAngle[frameCut];
        return direction >= 0 ? frame.Angle(direction) : null;
    }

    private static double LogSeconds(double seconds) => Math.Log(seconds + 0.02);

    private static double LogCount(int count) => Math.Log(1 + count);

    private static double Distance(double x, double y) => Math.Sqrt(x * x + y * y);

    private sealed class FeatureRow
    {
        private readonly double[] values = new double[Names.Length];

        public double this[string name]
        {
            set => values[Index[name]] = value;
        }

        public void SetAngle(string sine, string cosine, double degrees)
        {
            this[sine] = WithoutNoise(Math.Sin(ToRadians(degrees)));
            this[cosine] = WithoutNoise(Math.Cos(ToRadians(degrees)));
        }

        // cos(90 degrees) is 6e-17: the trees would split on it
        private static double WithoutNoise(double value) => Math.Abs(value) < 1e-9 ? 0 : value;

        public float[] ToFloats() => values.Select(v => (float)v).ToArray();
    }
}
