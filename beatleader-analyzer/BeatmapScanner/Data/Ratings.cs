using Analyzer.BeatmapScanner.Data;
using Parser.Map.Difficulty.V3.Grid;
using System;
using System.Collections.Generic;

namespace beatleader_analyzer.BeatmapScanner.Data;

public class Ratings
{
    /// <summary>Base of <see cref="TechPassFactor"/></summary>
    public const double TechPassBase = 1.25408;

    /// <summary>The tech rating's factor for the map's pass: near 0 on very easy maps, near 1 on hard ones.</summary>
    public static double TechPassFactor(double pass) => 1.0 - Math.Pow(TechPassBase, -pass);

    public string Characteristic { get; set; }
    public string Difficulty { get; set; }
    public double PassRating { get; set; }
    public double TechRating { get; set; }
    /// <summary>Multi-note hits (stacks, windows, sliders...) and chains per swing</summary>
    public double MultiPercentage { get; set; }
    public double LinearPercentage { get; set; }
    public double PeakSustainedEBPM { get; set; }
    /// <summary>Mean distance between the entries of consecutive swings of a hand, in meters</summary>
    public double HitDistance { get; set; }
    /// <summary>
    /// Mean difficulty of the hardest 10% of swings over the hardest 8 seconds' average. Above 1, the hardest swings are
    /// scattered over the map instead of packed in one part. 0 on one hand maps.
    /// </summary>
    public double HardSwingRatio { get; set; }
    public Statistics Statistics { get; set; } = new();
    public List<SwingData> SwingData { get; set; } = [];
    public List<Wall> DodgeWalls { get; set; } = [];
    public List<Wall> CrouchWalls { get; set; } = [];
}
