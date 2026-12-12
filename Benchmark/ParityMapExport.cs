#nullable enable
using Analyzer.BeatmapScanner.Algorithm;
using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer;
using Parser.Map.Difficulty.V3.Base;
using Parser.Map.Difficulty.V3.Grid;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Benchmark;

/// <summary>
/// Writes the maps of the training replays (parity3 files) as <see cref="ParityMapFile"/>, with ParityPredictor: the
/// model is trained on swings that no model has merged.
/// </summary>
internal static class ParityMapExport
{
    private const string Extension = ".json.gz";

    // The fields needed from a parity3 file
    private record ReplayFile(List<Replay> Replays);
    private record Replay(string Hash, string Difficulty, string Mode);

    public static async Task Run(string replayFolder, string outputFolder, MapCache maps, bool force)
    {
        var timer = Stopwatch.StartNew();
        Directory.CreateDirectory(outputFolder);
        var ids = Directory.EnumerateFiles(replayFolder, "*" + Extension).Select(f => Path.GetFileName(f)[..^Extension.Length])
            .Where(id => force || !File.Exists(Path.Combine(outputFolder, id + Extension))).ToList();
        Console.WriteLine($"{ids.Count} maps to export to {outputFolder}");

        int written = 0;
        ParityModel.Current = null;
        await Parallel.ForEachAsync(ids, async (id, _) =>
        {
            try
            {
                var map = await Export(id, Path.Combine(replayFolder, id + Extension), maps);
                map.Write(Path.Combine(outputFolder, id + Extension));
                int count = Interlocked.Increment(ref written);
                if (count % 250 == 0) Console.WriteLine($"{count} written ({timer.Elapsed:mm\\:ss})");
            }
            catch (Exception e)
            {
                Console.WriteLine($"{id} failed: {e.Message}");
            }
        });
        Console.WriteLine($"{written} written, {ids.Count - written} failed ({timer.Elapsed:mm\\:ss})");
    }

    private static async Task<ParityMapFile> Export(string id, string replayFile, MapCache maps)
    {
        // The version of the map that most replays were played on
        var (hash, difficulty, mode) = ParityMapFile.ReadGzip<ReplayFile>(replayFile).Replays.Where(r => r.Hash.Length > 0)
            .GroupBy(r => (Hash: r.Hash.ToLowerInvariant(), r.Difficulty, Mode: r.Mode.Length > 0 ? r.Mode : "Standard"))
            .OrderByDescending(g => g.Count()).First().Key;

        var map = await maps.Load(hash, mode, difficulty) ?? throw new FileNotFoundException($"no {mode} {difficulty} in map {hash}");
        var ratings = new Analyze().GetRating(map.Data, mode, difficulty, map.Bpm) ?? throw new InvalidDataException("not rated");
        var swings = ratings.SwingData.OrderBy(s => s.Cubes[0].Seconds).ThenBy(s => s.Cubes[0].Type).ToList();

        var file = new ParityMapFile
        {
            LeaderboardId = id,
            Hash = hash,
            Name = map.Name,
            Mapper = map.Mapper,
            Difficulty = difficulty,
            Mode = mode,
            MapVersion = map.Data.Version ?? "",
            Bpm = map.Bpm,
            Pass = Round(ratings.PassRating),
            Tech = Round(ratings.TechRating),
        };
        AddNotesAndSwings(file, map.Data, swings);
        file.Bombs = map.Data.Bombs.OrderBy(b => b.BpmTime).Select(b => new[] { Round(b.Seconds), Round(b.Beats), b.x, b.y }).ToList();
        file.Walls = map.Data.Walls.OrderBy(w => w.BpmTime)
            .Select(w => new[] { Round(w.Seconds), Round(w.DurationInSeconds), w.x, w.y, w.Width, w.Height }).ToList();
        file.Chains = map.Data.Chains.OrderBy(c => c.BpmTime)
            .Select(c => new[] { Round(c.Seconds), c.Color, c.x, c.y, c.CutDirection, c.tx, c.ty, c.SliceCount, Round(c.Squish) }).ToList();
        return file;
    }

    private static void AddNotesAndSwings(ParityMapFile file, DifficultyV3 data, List<SwingData> swings)
    {
        var swingOfNote = new Dictionary<Note, (Cube Cube, int Swing)>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < swings.Count; i++)
        {
            foreach (var cube in swings[i].Cubes) swingOfNote[cube.Note] = (cube, i);
        }
        var notes = data.Notes.OrderBy(n => n.BpmTime).ThenBy(n => n.Color).ThenBy(n => n.x).ThenBy(n => n.y).ThenBy(n => n.CutDirection).ToList();

        foreach (var note in notes)
        {
            double[] position = [Round(note.Seconds), Round(note.Beats), Round(note.BpmTime), note.x, note.y, note.Color, note.CutDirection,
                note.AngleOffset, Round(note.njs)];
            if (!swingOfNote.TryGetValue(note, out var found))
            {
                file.Notes.Add([.. position, 0, 0, 0, 0, -1, 0, 0, 0, 0, 0, 0, -1, -1]);
                continue;
            }
            var cube = found.Cube;
            var swing = swings[found.Swing];
            file.Notes.Add([.. position, Flag(cube.Chain), cube.TailLine, cube.TailLayer, Round(cube.Squish),
                found.Swing, Flag(cube.Head), Flag(cube.Tail), Flag(cube.Pattern), Flag(swing.Forehand), Flag(swing.ParityErrors),
                Flag(cube.BombAvoidance), Round(swing.Direction), Round(cube.ParityDirection)]);
        }

        foreach (var swing in swings)
        {
            file.Swings.Add([swing.Cubes[0].Type, notes.IndexOf(swing.Cubes[0].Note), swing.Cubes.Count, Round(swing.Direction),
                Flag(swing.Forehand), Flag(swing.ParityErrors), Flag(swing.BombAvoidance), Round(swing.AngleStrain),
                Round(swing.RotationAmount), Round(swing.SwingTech), Round(swing.ArcOffset), Round(swing.RepositioningDistance),
                Round(swing.SwingFrequency), Flag(swing.IsLinear)]);
        }
    }

    private static double Flag(bool value) => value ? 1 : 0;

    private static double Round(double value) => double.IsFinite(value) ? Math.Round(value, 4) : 0;
}
