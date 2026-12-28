using Analyzer.BeatmapScanner.Data;
using Parser.Map.Difficulty.V3.Grid;
using System;
using System.Collections.Generic;

namespace beatleader_analyzer.BeatmapScanner.Data;

public class Ratings
{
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
