namespace beatleader_analyzer.BeatmapScanner.Data;

/// <summary>What a difficulty is rated with, besides its notes.</summary>
internal class Modifiers
{
    public float BaseBpm { get; set; }
    /// <summary>Speed multiplier (BPM and NJS)</summary>
    public float Speed { get; set; } = 1;
    /// <summary>Extra NJS multiplier</summary>
    public float Njs { get; set; } = 1;
    public bool StrictAngles { get; set; }
    /// <summary>Format version of the difficulty file ("2.0.0", "3.3.0"...)</summary>
    public string MapVersion { get; set; } = "";
}
