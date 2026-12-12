namespace Analyzer.BeatmapScanner.Data;

public class Statistics
{
    public int Stacks { get; set; }
    public int Towers { get; set; }
    public int Sliders { get; set; }
    public int CurvedSliders { get; set; }
    public int Windows { get; set; }
    public int SlantedWindows { get; set; }
    public int Chains { get; set; }
    public int DodgeWalls { get; set; }
    public float DodgeWallDuration { get; set; }
    public int CrouchWalls { get; set; }
    public float CrouchWallDuration { get; set; }
    public int ParityErrors { get; set; }
    public int BombAvoidances { get; set; }
    public int LinearSwings { get; set; }
    /// <summary>Notes hidden behind the previous note of the same spot</summary>
    public int Inlines { get; set; }
}
