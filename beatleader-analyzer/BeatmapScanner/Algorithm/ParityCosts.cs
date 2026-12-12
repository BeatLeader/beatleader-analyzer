using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Helper;
using System;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>
/// What a swing costs the player after the previous one, for ParityPredictor. Fitted on top players' replays. The cost adds
/// up:
/// - comfort: how far the swing is from the natural direction of its parity;
/// - rotation: how far it is from the natural follow-up of the previous swing (the reverse direction, or the same one after
///   a reset);
/// - reset: needs time, so it's cheap after a long gap and very expensive on fast patterns;
/// - backhand: players reset into forehands when they have the time.
/// </summary>
public class ParityCosts
{
    private const double RotationExponent = 3.0;

    public double ComfortWeight { get; set; } = 1.5;
    public double RotationWeight { get; set; } = 1.5;
    public double BackhandCost { get; set; } = 0.5;
    public double ResetTime { get; set; } = 0.2;
    public double ResetExponent { get; set; } = 1.5;
    public double ResetConstant { get; set; } = 0.5;
    /// <summary>Resets are cheaper when bombs push the hand away</summary>
    public double BombResetFactor { get; set; } = 0.25;
    /// <summary>Weight of <see cref="ArrowPairCosts"/></summary>
    public double PairScale { get; set; } = 1;
    /// <summary>Extra cost of the resets that aren't expected in the map's style</summary>
    public double Extra { get; set; }

    // Added to the reset cost between two single arrows, [previous arrow, arrow]: right, up-right, up, up-left, left,
    // down-left, down, down-right, for the right hand. Players almost never reset after up then right, but nearly always
    // after down then down.
    private static readonly double[,] ArrowPairCosts =
    {
        { 0, 0.375, -2.625, 1.5, -1.3125, -0.9375, -0.375, 0 },
        { 0.5625, 0, 0, 0.75, 0.75, 0.75, 0.1875, 0.75 },
        { 1.5, 0, 0, 0, 0.375, 0.75, 0, 0.75 },
        { 1.5, -0.1875, 0, 0, 0, 0, -0.9375, -0.375 },
        { 0.375, 0.75, 1.125, 0, 0, 0, -2.625, 0.375 },
        { 2.25, -0.375, 0.75, 1.5, 0, -0.375, -3, 0.375 },
        { 1.5, 0, 0.75, 1.5, -1.5, -3, -3, -1.5 },
        { 0, -0.375, -1.3125, 1.125, -0.75, -0.375, 0, 0 },
    };

    // Cut direction to index in the table; the left hand uses the mirror image
    private static readonly int[] RightHandArrow = [2, 6, 4, 0, 3, 1, 5, 7];
    private static readonly int[] LeftHandArrow = [2, 6, 0, 4, 1, 3, 7, 5];

    internal double Of(PredictedSwing previous, bool previousForehand, PredictedSwing swing, bool forehand, bool isRightHand, bool isExpectedReset)
    {
        double direction = swing.Head.Direction;
        double discomfort = Math.Abs(AngleDifference(NeutralAngle(forehand, isRightHand), direction)) / 180.0;
        double cost = ComfortWeight * discomfort * discomfort;
        if (!forehand) cost += BackhandCost;

        bool isReset = previousForehand == forehand;
        double followUp = isReset ? previous.Head.Direction : Mod(previous.Head.Direction + 180, 360);
        double rotation = Math.Abs(AngleDifference(followUp, direction)) / 180.0;
        cost += RotationWeight * Math.Pow(rotation, RotationExponent);

        if (isReset) cost += ResetCost(previous, swing, isRightHand) + (isExpectedReset ? 0 : Extra);
        return cost;
    }

    private double ResetCost(PredictedSwing previous, PredictedSwing swing, bool isRightHand)
    {
        double gap = Math.Max(0.02, swing.Head.Seconds - previous.Tail.Seconds);
        double cost = Math.Pow(ResetTime / gap, ResetExponent) + ResetConstant;
        if (previous.IsSingleArrow && swing.IsSingleArrow)
        {
            var arrow = isRightHand ? RightHandArrow : LeftHandArrow;
            cost = Math.Max(0, cost + PairScale * ArrowPairCosts[arrow[previous.Head.CutDirection], arrow[swing.Head.CutDirection]]);
        }
        return swing.Head.BombAvoidance ? cost * BombResetFactor : cost;
    }
}

/// <summary>First and last note of a swing, as the parity predictor sees it</summary>
internal readonly record struct PredictedSwing(Cube Head, Cube Tail, bool IsPattern)
{
    public bool IsSingleArrow => !IsPattern && Head.CutDirection is >= 0 and < Dot;
}
