#nullable enable
using System;
using System.Linq;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>What the model says of the swings of a hand. Directions are in the right hand's frame (HandFrame).</summary>
public record ParityPrediction(bool[] Forehand, bool[] MergedWithPrevious, double[] Direction);

/// <summary>A prediction with everything that led to it</summary>
public record ParityEvaluation(ParityInputs Inputs, NetworkScores Scores, double[] TreeForehand, double[] TreeReset, ParityPrediction Prediction);

/// <summary>
/// Finds the most likely parities of a hand from the scores of the network and the trees, taking all its swings together
/// (Viterbi over the two parities). Same constants and steps as production.py of beatsaber-replays-ai-2's paritymodel.
/// </summary>
internal static class ParityDecoder
{
    private const double TreeWeight = 0.5;
    private const double TreeParityWeight = TreeWeight * 0.35;
    private const double MinProbability = 1e-5;

    public static ParityPrediction Decode(NetworkScores scores, double[] treeForehand, double[] treeReset)
    {
        int count = scores.Keep.Length;
        var forehandScore = new double[count];
        var backhandScore = new double[count];
        var keepScore = new double[count];
        for (int i = 0; i < count; i++)
        {
            double forehandProbability = Probability(treeForehand[i]);
            backhandScore[i] = scores.Backhand[i] + TreeParityWeight * Math.Log(1 - forehandProbability);
            forehandScore[i] = scores.Forehand[i] + TreeParityWeight * Math.Log(forehandProbability);

            double resetProbability = Probability(treeReset[i]);
            double treeKeep = Math.Log(resetProbability) - Math.Log(1 - resetProbability);
            // The trees can't tell a merged swing: they can't push it towards alternating
            if (scores.Merge[i] > 0) treeKeep = Math.Max(treeKeep, 0);
            keepScore[i] = scores.Keep[i] + TreeWeight * treeKeep;
        }

        var forehand = BestPath(forehandScore, backhandScore, keepScore);
        return new ParityPrediction(forehand,
            MergedWithPrevious: forehand.Select((isForehand, i) => i > 0 && isForehand == forehand[i - 1] && scores.Merge[i] > 0).ToArray(),
            Direction: forehand.Select((isForehand, i) => Angle(isForehand ? scores.ForehandDirection[i] : scores.BackhandDirection[i])).ToArray());
    }

    // The parities with the highest total of their scores, with keepScore for every swing that keeps the previous parity
    private static bool[] BestPath(double[] forehandScore, double[] backhandScore, double[] keepScore)
    {
        int count = forehandScore.Length;
        var keepsForehand = new bool[count];
        var keepsBackhand = new bool[count];
        double forehandTotal = forehandScore[0], backhandTotal = backhandScore[0];
        for (int i = 1; i < count; i++)
        {
            double keptForehand = forehandTotal + keepScore[i], keptBackhand = backhandTotal + keepScore[i];
            keepsForehand[i] = keptForehand >= backhandTotal;
            keepsBackhand[i] = keptBackhand >= forehandTotal;
            (forehandTotal, backhandTotal) = (
                Math.Max(keptForehand, backhandTotal) + forehandScore[i],
                Math.Max(keptBackhand, forehandTotal) + backhandScore[i]);
        }

        var isForehand = new bool[count];
        isForehand[^1] = forehandTotal >= backhandTotal;
        for (int i = count - 1; i > 0; i--)
        {
            bool keeps = isForehand[i] ? keepsForehand[i] : keepsBackhand[i];
            isForehand[i - 1] = keeps ? isForehand[i] : !isForehand[i];
        }
        return isForehand;
    }

    private static double Probability(double logit) => Math.Clamp(1 / (1 + Math.Exp(-logit)), MinProbability, 1 - MinProbability);

    private static double Angle((float X, float Y) direction) => HandFrame.Mod360(Math.Atan2(direction.Y, direction.X) * 180 / Math.PI);
}
