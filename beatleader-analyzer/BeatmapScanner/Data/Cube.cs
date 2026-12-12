using Parser.Map.Difficulty.V3.Grid;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace Analyzer.BeatmapScanner.Data;

/// <summary>A color note with what the analysis found about it. Angles are in degrees, counter-clockwise, 0 = right.</summary>
public class Cube
{
    public Note Note { get; set; }
    /// <summary>Beat as written in the map file</summary>
    public float JsonTime { get; set; }
    /// <summary>Beat with the BPM changes applied</summary>
    public float BpmTime { get; set; }
    public float Seconds { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    /// <summary>0 = red (left hand), 1 = blue (right hand)</summary>
    public int Type { get; set; }
    public int CutDirection { get; set; }
    public double AngleOffset { get; set; }
    /// <summary>Cut angle: the arrow's, or the estimated one for a dot (-1 when not known yet)</summary>
    public double Direction { get; set; } = -1;
    /// <summary>Direction the parity predictor saw (swing creation can change Direction afterwards)</summary>
    public double ParityDirection { get; set; } = -1;
    /// <summary>Direction the parity model gives to the note's swing, -1 when none</summary>
    public double ModelDirection { get; set; } = -1;
    public float Njs { get; set; }
    /// <summary>First note of its swing</summary>
    public bool Head { get; set; }
    /// <summary>Last note of a swing with several notes</summary>
    public bool Tail { get; set; }
    /// <summary>Part of a swing with several notes</summary>
    public bool Pattern { get; set; }
    public bool Forehand { get; set; } = true;
    /// <summary>Its swing is a reset (same parity as the previous swing)</summary>
    public bool ParityErrors { get; set; }
    /// <summary>Bombs before its swing force the hand to move away</summary>
    public bool BombAvoidance { get; set; }
    /// <summary>Head of a chain; the Tail* properties and Squish describe the chain</summary>
    public bool Chain { get; set; }
    public int TailLine { get; set; }
    public int TailLayer { get; set; }
    public int TailCutDirection { get; set; }
    public double TailDirection { get; set; } = -1;
    public float Squish { get; set; }

    public bool IsDot => CutDirection == Dot;

    public Cube()
    {
    }

    public Cube(Cube other)
    {
        Note = other.Note;
        JsonTime = other.JsonTime;
        BpmTime = other.BpmTime;
        Seconds = other.Seconds;
        X = other.X;
        Y = other.Y;
        Type = other.Type;
        CutDirection = other.CutDirection;
        AngleOffset = other.AngleOffset;
        Direction = other.Direction;
        ParityDirection = other.ParityDirection;
        ModelDirection = other.ModelDirection;
        Njs = other.Njs;
        Head = other.Head;
        Tail = other.Tail;
        Pattern = other.Pattern;
        Forehand = other.Forehand;
        ParityErrors = other.ParityErrors;
        BombAvoidance = other.BombAvoidance;
        Chain = other.Chain;
        TailLine = other.TailLine;
        TailLayer = other.TailLayer;
        TailCutDirection = other.TailCutDirection;
        TailDirection = other.TailDirection;
        Squish = other.Squish;
    }

    public Cube(Note note)
    {
        Note = note;
        JsonTime = note.Beats;
        BpmTime = note.BpmTime;
        Seconds = note.Seconds;
        X = note.x;
        Y = note.y;
        Type = note.Color;
        CutDirection = note.CutDirection;
        AngleOffset = note.AngleOffset;
        Njs = note.njs;
        if (!IsDot) Direction = Mod(DirectionToDegree[note.CutDirection] + note.AngleOffset, 360);
    }
}
