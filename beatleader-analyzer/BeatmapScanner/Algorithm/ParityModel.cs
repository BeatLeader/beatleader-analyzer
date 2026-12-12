using Analyzer.BeatmapScanner.Data;
using Parser.Map.Difficulty.V3.Grid;
using System.Collections.Generic;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>
/// Predicts the parity of both hands together. It sets Forehand, ParityErrors and ModelDirection on every cube, and can
/// merge swings by changing their Head, Tail and Pattern.
/// </summary>
public interface IParityModel
{
    void Predict(ParityModelInput input);
}

public class ParityModelInput
{
    /// <summary>Preprocessed cubes of the left hand, empty when it has too few notes</summary>
    public List<Cube> Red { get; set; } = [];
    public List<Cube> Blue { get; set; } = [];
    public List<Bomb> Bombs { get; set; } = [];
    public List<Wall> Walls { get; set; } = [];
    public float Bpm { get; set; }
    public string MapVersion { get; set; } = "";
}

public static class ParityModel
{
    /// <summary>The model the analyzer uses; null for <see cref="ParityPredictor"/></summary>
    public static IParityModel Current { get; set; } = new Parity.MlParityModel();
}
