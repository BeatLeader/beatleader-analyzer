using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Helper;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>
/// Tech rating: the average wrist work (angle strain and rotation) of the most technical half of the swings, each weighted by
/// its speed. Arm movement (repositioning) belongs to pass. docs/ratings.md tells how the constants were chosen.
/// </summary>
public static class TechRating
{
    // Tech pp is proportional to it: RatingAPI's PpFormula.TechWeight goes with it. portaBLe settings Tech.*.
    // 13.92 (PpFormula.TechWeight 5.325, the same tech pp as 18.1 / 4.0961): the top tech map at prod's level, SONG REQUEST
    // ExpertPlus 21.84 -> 16.8 (prod's top: stasis 17.36); the median 4.30 -> 3.31 (prod 4.28)
    public static double Scale { get; set; } = 13.92;
    private const double StrainPower = 1.25;
    private const double RotationWeight = 6.0;
    private const double RotationPower = 1.25;

    // Each swing's wrist work x (1 - e^(-its swings per second / SpeedReference))^SpeedPower, in real time: a turn of the wrist with little
    // time for it is harder than the same turn with plenty. It replaced a factor of the whole map's pass, which slow tech maps
    // didn't feel and which a fast section raised for every swing of the map, even with no tech in it.
    public static double SpeedReference { get; set; } = 8.0;
    // The weight to this power: above 1, slow swings lose more of their tech. 2 took too much from slow tech maps (against prod's
    // pass factor: 0.72 of prod's tech under 2 notes per second, 1.16 over 8; GET GET DOWN ExpertPlus 16.77 -> 9.94); 1.5 is flat
    // from 3 to 8 notes per second (1.30 under 2, 1.13 over 8), with Scale 18.1 for prod's median tech (4.28).
    public static double SpeedPower { get; set; } = 1.5;
    // The share of their wrist work linear swings keep (straight back along the previous swing, after a linear one): a stream
    // keeps the wrist at one angle, so its strain isn't tech, but the speed weight made it most of the tech of fast linear maps
    public static double LinearWeight { get; set; } = 0.1;
    // The map's tech, Pivot x (tech / Pivot)^Power: below 1, it spreads the low maps and pulls in the top ones, which are left
    // where they are at the pivot
    public static double Power { get; set; } = 1.0;
    public static double Pivot { get; set; } = 6.0;

    /// <summary>The weight of a swing's wrist work in speed weighted tech</summary>
    public static double SpeedWeight(double swingsPerSecond) =>
        swingsPerSecond > 0 ? Math.Pow(1 - Math.Exp(-swingsPerSecond / SpeedReference), SpeedPower) : 0;

    /// <summary>Sorts <paramref name="swings"/> by tech</summary>
    internal static double Calculate(List<SwingData> swings, Modifiers modifiers)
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
            swing.SwingTech *= SpeedWeight(swing.SwingFrequency * modifiers.Speed);
            if (swing.IsLinear) swing.SwingTech *= LinearWeight;
        }

        swings.Sort((a, b) => a.SwingTech.CompareTo(b.SwingTech));
        double averageTech = swings.Skip(swings.Count / 2).Average(s => s.SwingTech);
        double tech = Scale * averageTech;
        return tech > 0 ? Pivot * Math.Pow(tech / Pivot, Power) : 0;
    }
}
