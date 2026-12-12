using Analyzer.BeatmapScanner.Data;
using Parser.Map.Difficulty.V3.Grid;
using System.Collections.Generic;
using System.Linq;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;

namespace Analyzer.BeatmapScanner.Algorithm;

/// <summary>The map's color notes as cubes in time order, with the chains on their head notes.</summary>
internal static class CubeCreation
{
    public static List<Cube> Create(List<Note> notes, List<Chain> chains)
    {
        var cubes = notes.Select(note => new Cube(note)).ToList();
        cubes.Sort(Compare);

        foreach (var chain in chains)
        {
            var head = cubes.FirstOrDefault(c => c.BpmTime == chain.BpmTime && c.Type == chain.Color && c.X == chain.x && c.Y == chain.y
                && c.CutDirection == chain.CutDirection);
            if (head == null) continue;

            head.Chain = true;
            head.TailLine = chain.tx;
            head.TailLayer = chain.ty;
            head.TailCutDirection = chain.TailCutDirection;
            head.TailDirection = Mod(DirectionToDegree[chain.TailCutDirection], 360);
            head.Squish = chain.Squish;
        }
        return cubes;
    }

    private static int Compare(Cube a, Cube b)
    {
        int order = a.BpmTime.CompareTo(b.BpmTime);
        if (order == 0) order = a.Type.CompareTo(b.Type);
        if (order == 0) order = a.X.CompareTo(b.X);
        if (order == 0) order = a.Y.CompareTo(b.Y);
        return order != 0 ? order : a.CutDirection.CompareTo(b.CutDirection);
    }
}
