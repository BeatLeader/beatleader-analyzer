using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Helper;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>
/// Tech rating: the average wrist work (angle strain and rotation) of the most technical half of the swings, lowered on
/// maps with a low pass. Arm movement (repositioning) belongs to pass. docs/ratings.md tells how the constants were chosen.
/// </summary>
public static class TechRating
{
    // Tech pp is proportional to it: RatingAPI's PpFormula.TechWeight and TechTopKnee go with it
    private const double Scale = 6.0;
    private const double StrainPower = 1.25;
    private const double RotationWeight = 6.0;
    private const double RotationPower = 1.25;

    // ---- Speed weighted tech (experiment, portaBLe settings Tech.*) ----------------------------------------------------------
    // Each swing's wrist work x (1 - e^(-its swings per second / SpeedReference)), real time, instead of the whole map's pass
    // factor: a turn of the wrist with little time for it is harder than the same turn with plenty, wherever it is in the map.
    // SpeedScale replaces Scale, to keep the ratings' level.
    public static bool SpeedWeighted { get; set; }
    public static double SpeedReference { get; set; } = 4.0;
    public static double SpeedScale { get; set; } = 6.0;

    /// <summary>The weight of a swing's wrist work in speed weighted tech</summary>
    public static double SpeedWeight(double swingsPerSecond) =>
        swingsPerSecond > 0 ? 1 - Math.Exp(-swingsPerSecond / SpeedReference) : 0;

    /// <summary>Sorts <paramref name="swings"/> by tech</summary>
    internal static double Calculate(List<SwingData> swings, double pass, Modifiers modifiers)
    {
        if (swings.Count <= 2) return 0;

        foreach (var swing in swings)
        {
            double buff = NjsBuff.Of(swing, modifiers);
            swing.AngleStrain *= buff;
            swing.RepositioningDistance *= buff;
            swing.RotationAmount *= buff;
            swing.SwingTech = Math.Pow(swing.AngleStrain, StrainPower) + RotationWeight * Math.Pow(swing.RotationAmount, RotationPower);
            // Players don't see resets as tech: without this, reset maps get the top tech ratings
            if (swing.ParityErrors) swing.SwingTech /= 2;
            if (SpeedWeighted) swing.SwingTech *= SpeedWeight(swing.SwingFrequency * modifiers.Speed);
        }

        swings.Sort((a, b) => a.SwingTech.CompareTo(b.SwingTech));
        double averageTech = swings.Skip(swings.Count / 2).Average(s => s.SwingTech);
        return SpeedWeighted ? SpeedScale * averageTech : Scale * averageTech * Ratings.TechPassFactor(pass);
    }
}
