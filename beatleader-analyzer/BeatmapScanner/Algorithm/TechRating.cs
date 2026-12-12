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
internal static class TechRating
{
    // Tech pp is proportional to it: RatingAPI's PpFormula.TechWeight and TechTopKnee go with it
    private const double Scale = 6.0;
    private const double StrainPower = 1.25;
    private const double RotationWeight = 6.0;
    private const double RotationPower = 1.25;

    /// <summary>Sorts <paramref name="swings"/> by tech</summary>
    public static double Calculate(List<SwingData> swings, double pass, Modifiers modifiers)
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
        }

        swings.Sort((a, b) => a.SwingTech.CompareTo(b.SwingTech));
        double averageTech = swings.Skip(swings.Count / 2).Average(s => s.SwingTech);
        return Scale * averageTech * Ratings.TechPassFactor(pass);
    }
}
