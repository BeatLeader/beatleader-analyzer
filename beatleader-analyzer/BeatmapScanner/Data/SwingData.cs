using System.Collections.Generic;
using System.Linq;

namespace Analyzer.BeatmapScanner.Data;

/// <summary>One swing of a hand (one note, or several hit together) and its difficulty.</summary>
public class SwingData
{
    public List<Cube> Cubes { get; set; }
    public double BpmTime { get; set; }
    /// <summary>Angle of the swing in degrees, counter-clockwise, 0 = right</summary>
    public double Direction { get; set; }
    /// <summary>Where the saber enters the first note and leaves the last one, in meters (GridPosition)</summary>
    public (double x, double y) EntryPosition { get; set; }
    public (double x, double y) ExitPosition { get; set; }
    public bool Forehand { get; set; }
    /// <summary>A reset: same parity as the previous swing</summary>
    public bool ParityErrors { get; set; }
    public bool BombAvoidance { get; set; }
    public bool IsLinear { get; set; }
    /// <summary>A reset too fast to be a real one</summary>
    public bool FalsePositive { get; set; }
    /// <summary>One of the MultiNoteClassifier names</summary>
    public string PatternType { get; set; } = "Single";

    // Movement
    public double AngleStrain { get; set; }
    public double RepositioningDistance { get; set; }
    public double RotationAmount { get; set; }
    /// <summary>Swings per second, from the time since the previous swing</summary>
    public double SwingFrequency { get; set; }
    /// <summary>Distance between this swing's entry and the previous one's, in meters</summary>
    public double HitDistance { get; set; }
    /// <summary>Part of a single dot's direction that comes from the arm's arc (DotDirections)</summary>
    public double ArcOffset { get; set; }

    // Difficulty, with the intermediate values for exports
    public double DistanceDiff { get; set; }
    public double SwingSpeed { get; set; }
    public double Stress { get; set; }
    public double LowSpeedFalloff { get; set; }
    public double StressMultiplier { get; set; }
    public double NjsBuff { get; set; } = 1.0;
    public double WallBuff { get; set; } = 1.0;
    public bool IsStream { get; set; }
    public double SwingDiff { get; set; }
    public double SwingTech { get; set; }

    public SwingData(List<Cube> cubes)
    {
        var head = cubes[0];
        Cubes = cubes;
        BpmTime = head.BpmTime;
        Direction = head.Direction;
        Forehand = head.Forehand;
        ParityErrors = head.ParityErrors;
        BombAvoidance = cubes.Any(c => c.BombAvoidance);
    }
}
