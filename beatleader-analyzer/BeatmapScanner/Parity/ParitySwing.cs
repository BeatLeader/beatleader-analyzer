#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Analyzer.BeatmapScanner.Data;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>
/// A swing as the parity model sees it. Numbers are rounded to 4 decimals like in its training data (Benchmark's
/// paritymaps), so notes exactly half a second apart stay exactly half a second apart.
/// </summary>
public class ParitySwing
{
    /// <summary>In time order</summary>
    public List<Cube> Cubes { get; }
    public double StartSeconds { get; }
    public double EndSeconds { get; }
    public double StartBeat { get; }
    public double EndBeat { get; }
    public double Direction { get; }
    public double Njs { get; }
    public bool AvoidsBombs { get; }

    public Cube Head => Cubes[0];
    public Cube Tail => Cubes[^1];

    private ParitySwing(IEnumerable<Cube> cubes)
    {
        Cubes = cubes.OrderBy(c => c.Seconds).ThenBy(c => c.BpmTime).ThenBy(c => c.X).ThenBy(c => c.Y).ThenBy(c => c.CutDirection).ToList();
        StartSeconds = Round(Head.Seconds);
        EndSeconds = Round(Tail.Seconds);
        StartBeat = Round(Head.JsonTime);
        EndBeat = Round(Tail.JsonTime);
        Direction = Round(Head.Direction);
        Njs = Round(Head.Njs);
        AvoidsBombs = Cubes.Any(c => c.BombAvoidance);
    }

    /// <summary>The swings of a hand's preprocessed cubes, in time order</summary>
    public static List<ParitySwing> Group(List<Cube> cubes)
    {
        var groups = new List<List<Cube>>();
        foreach (var cube in cubes)
        {
            if (!cube.Pattern || cube.Head || groups.Count == 0) groups.Add([cube]);
            else groups[^1].Add(cube);
        }
        return groups.Select(g => new ParitySwing(g)).OrderBy(s => s.StartSeconds).ToList();
    }

    public static double Round(double value) => double.IsFinite(value) ? Math.Round(value, 4) : 0;
}
