#nullable enable
using Analyzer.BeatmapScanner.Algorithm;
using Analyzer.BeatmapScanner.Parity;
using beatleader_analyzer;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Benchmark;

/// <summary>Analyzer time per map with ParityPredictor and with the parity model, on one thread.</summary>
internal static class ParityModelSpeed
{
    public static async Task Run(string mapFolder, int count, MapCache cache)
    {
        var maps = new List<CachedMap>();
        foreach (string path in Directory.EnumerateFiles(mapFolder, "*.json.gz").Order().Take(count))
        {
            var file = ParityMapFile.Read(path);
            if (await cache.Load(file.Hash, file.Mode, file.Difficulty) is CachedMap map) maps.Add(map);
        }
        Console.WriteLine($"{maps.Count} maps, {maps.Sum(m => m.Data.Notes.Count)} notes");

        MlParityModel.UseCache = false;
        foreach (var model in new IParityModel?[] { null, new MlParityModel() })
        {
            ParityModel.Current = model;
            // Loads the model and compiles the code before the measure
            foreach (var map in maps.Take(5)) Rate(map);

            var timer = Stopwatch.StartNew();
            foreach (var map in maps) Rate(map);
            Console.WriteLine($"  {model?.GetType().Name ?? nameof(ParityPredictor),-16} {timer.Elapsed.TotalMilliseconds / maps.Count,8:F1} ms per map");
        }
    }

    private static void Rate(CachedMap map) => new Analyze().GetRating(map.Data, map.Mode, map.Difficulty, map.Bpm);
}
