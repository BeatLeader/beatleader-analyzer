using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer;
using beatleader_analyzer.BeatmapScanner.Data;
using beatleader_parser;
using Newtonsoft.Json;
using Parser.Map;
using Parser.Map.Difficulty.V3.Grid;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;

namespace Benchmark;

/// <summary>HTML reports of a map's analysis. The pages are templates in the Reports folder, filled with the data as JSON.</summary>
internal static class MapReports
{
    private static readonly string[] Directions = ["RIGHT", "UP-RIGHT", "UP", "UP-LEFT", "LEFT", "DOWN-LEFT", "DOWN", "DOWN-RIGHT"];

    /// <summary>Ratings, patterns, walls and hardest swings of every difficulty</summary>
    public static void Overview(string source, string outputPath, bool open) => Write(source, "overview.html", outputPath, open, rating => new
    {
        rating.Characteristic,
        rating.Difficulty,
        Ratings = new Dictionary<string, object>
        {
            ["Pass"] = Math.Round(rating.PassRating, 2),
            ["Tech"] = Math.Round(rating.TechRating, 2),
            ["Swings"] = rating.SwingData.Count,
            ["Peak EBPM"] = Math.Round(rating.PeakSustainedEBPM),
            ["Linear swings"] = $"{rating.LinearPercentage:P0}",
        },
        Patterns = rating.Statistics,
        DodgeWalls = rating.DodgeWalls.Select(WallRow),
        CrouchWalls = rating.CrouchWalls.Select(WallRow),
        HardestSwings = rating.SwingData.OrderByDescending(s => s.SwingDiff).Take(10).Select(SwingRow),
    });

    /// <summary>Every swing of every difficulty, with all the values that make its difficulty and tech</summary>
    public static void Swings(string source, string outputPath, bool open) => Write(source, "swings.html", outputPath, open, rating => new
    {
        rating.Characteristic,
        rating.Difficulty,
        Pass = Math.Round(rating.PassRating, 2),
        Tech = Math.Round(rating.TechRating, 2),
        Swings = rating.SwingData.Select(SwingRow),
    });

    private static void Write(string source, string template, string outputPath, bool open, Func<Ratings, object> report)
    {
        var map = Load(source);
        if (map == null)
        {
            Console.WriteLine($"Can't load a map from {source}");
            return;
        }

        var ratings = map.Info._difficultyBeatmapSets
            .SelectMany(set => new Analyze().GetRating(map, set._beatmapCharacteristicName) ?? [])
            .ToList();
        foreach (var rating in ratings)
        {
            Console.WriteLine($"{rating.Characteristic} {rating.Difficulty}: pass {rating.PassRating:F2}, tech {rating.TechRating:F2}");
        }
        if (ratings.Count == 0) return;

        string html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Reports", template))
            .Replace("{{SONG}}", WebUtility.HtmlEncode(map.Info._songName))
            .Replace("{{ARTIST}}", WebUtility.HtmlEncode(map.Info._songAuthorName))
            .Replace("{{MAPPER}}", WebUtility.HtmlEncode(map.Info._levelAuthorName))
            .Replace("{{BPM}}", map.Info._beatsPerMinute.ToString())
            .Replace("{{DATA}}", JsonConvert.SerializeObject(ratings.Select(report)));
        File.WriteAllText(outputPath, html);

        Console.WriteLine($"Report written to {Path.GetFullPath(outputPath)}");
        if (open) Process.Start(new ProcessStartInfo(Path.GetFullPath(outputPath)) { UseShellExecute = true });
    }

    // source: BeatSaver download link, zip file or map folder
    private static BeatmapV3 Load(string source)
    {
        if (source.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return new Parse().TryDownloadLink(source);
        if (Directory.Exists(source)) return new Parse().TryLoadPath(source);
        return File.Exists(source) ? new Parse().TryLoadZip(new MemoryStream(File.ReadAllBytes(source))) : null;
    }

    private static object WallRow(Wall wall) => new
    {
        Beat = Math.Round(wall.Beats, 3),
        Seconds = Math.Round(wall.DurationInSeconds, 3),
        Position = $"({wall.x}, {wall.y})",
        Size = $"{wall.Width} × {wall.Height}",
    };

    private static object SwingRow(SwingData swing)
    {
        var head = swing.Cubes[0];
        double baseDifficulty = swing.SwingSpeed * swing.LowSpeedFalloff * swing.StressMultiplier;
        return new
        {
            Beat = Math.Round(head.JsonTime, 3),
            Hand = head.Type == 0 ? "Red" : "Blue",
            Position = $"({head.X}, {head.Y})",
            Entry = $"({swing.EntryPosition.x:F2}, {swing.EntryPosition.y:F2})",
            Exit = $"({swing.ExitPosition.x:F2}, {swing.ExitPosition.y:F2})",
            Angle = Math.Round(swing.Direction, 1),
            Direction = Directions[(int)Math.Round(((swing.Direction % 360) + 360) % 360 / 45) % 8],
            Parity = swing.Forehand ? "Forehand" : "Backhand",
            Pattern = swing.PatternType,
            Flags = Flags(swing),
            Frequency = Math.Round(swing.SwingFrequency, 3),
            DistanceFactor = Math.Round(swing.DistanceDiff, 3),
            Speed = Math.Round(swing.SwingSpeed, 3),
            AngleStrain = Math.Round(swing.AngleStrain, 3),
            Repositioning = Math.Round(swing.RepositioningDistance, 3),
            Rotation = Math.Round(swing.RotationAmount, 3),
            Stress = Math.Round(swing.Stress, 3),
            LowSpeedFactor = Math.Round(swing.LowSpeedFalloff, 3),
            StressFactor = Math.Round(swing.StressMultiplier, 3),
            Buffs = baseDifficulty > 0 ? Math.Round(swing.SwingDiff / baseDifficulty, 3) : 1,
            Difficulty = Math.Round(swing.SwingDiff, 3),
            Tech = Math.Round(swing.SwingTech, 3),
        };
    }

    private static string Flags(SwingData swing)
    {
        var flags = new List<string>();
        if (swing.ParityErrors) flags.Add(swing.FalsePositive ? "Reset (false)" : "Reset");
        if (swing.BombAvoidance) flags.Add("Bomb");
        if (swing.IsLinear) flags.Add("Linear");
        return string.Join(", ", flags);
    }
}
