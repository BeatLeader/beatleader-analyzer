#nullable enable
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace Benchmark;

/// <summary>
/// A map as the analyzer sees it, for the training of the parity model (dataset.py of beatsaber-replays-ai-2's
/// paritymodel reads these files). Rows are arrays of numbers to keep them small.
/// </summary>
internal class ParityMapFile
{
    public int Version { get; set; } = 1;
    public string LeaderboardId { get; set; } = "";
    public string Hash { get; set; } = "";
    public string Name { get; set; } = "";
    public string Mapper { get; set; } = "";
    public string Difficulty { get; set; } = "";
    public string Mode { get; set; } = "";
    public string MapVersion { get; set; } = "";
    public float Bpm { get; set; }
    public double Pass { get; set; }
    public double Tech { get; set; }
    public string[] NoteColumns { get; set; } =
    [
        "Seconds", "Beats", "BpmTime", "X", "Y", "Color", "Cut", "AngleOffset", "Njs", "Chain", "ChainTailX", "ChainTailY", "ChainSquish",
        // Swing: index in Swings, -1 when the analyzer left the note out
        "Swing", "Head", "Tail", "Pattern", "Forehand", "ParityErrors", "BombAvoidance", "Direction", "ParityDirection",
    ];
    public string[] SwingColumns { get; set; } =
    [
        "Hand", "FirstNote", "Notes", "Direction", "Forehand", "ParityErrors", "BombAvoidance", "AngleStrain", "RotationAmount",
        "SwingTech", "ArcOffset", "RepositioningDistance", "SwingFrequency", "IsLinear",
    ];
    public List<double[]> Notes { get; set; } = [];
    public List<double[]> Swings { get; set; } = [];
    /// <summary>[seconds, beats, x, y]</summary>
    public List<double[]> Bombs { get; set; } = [];
    /// <summary>[seconds, duration seconds, x, y, width, height]</summary>
    public List<double[]> Walls { get; set; } = [];
    /// <summary>[seconds, color, x, y, cut, tail x, tail y, slice count, squish]</summary>
    public List<double[]> Chains { get; set; } = [];

    public static ParityMapFile Read(string path) => ReadGzip<ParityMapFile>(path);

    public static T ReadGzip<T>(string path)
    {
        using var stream = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
        return JsonSerializer.Deserialize<T>(stream)!;
    }

    public void Write(string path)
    {
        // An interrupted export never leaves half a file
        string temporary = path + ".tmp";
        using (var stream = new GZipStream(File.Create(temporary), CompressionLevel.Optimal)) JsonSerializer.Serialize(stream, this);
        File.Move(temporary, path, true);
    }
}
