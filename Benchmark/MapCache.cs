#nullable enable
using beatleader_parser;
using Parser.Map;
using Parser.Map.Difficulty.V3.Base;
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace Benchmark;

internal record CachedMap(DifficultyV3 Data, string Mode, string Difficulty, float Bpm, string Name, string Mapper);

/// <summary>
/// Maps by hash, from folders that hold them extracted (&lt;hash&gt;) or zipped (&lt;hash&gt;.zip). Missing maps are downloaded
/// from BeatSaver into the first folder.
/// </summary>
internal sealed class MapCache(string folderList)
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(2) };
    private static readonly string[] Difficulties = ["Easy", "Normal", "Hard", "Expert", "ExpertPlus"];

    private readonly string[] folders = folderList.Split(';', StringSplitOptions.RemoveEmptyEntries);

    public async Task<CachedMap?> Load(string hash, string mode, string difficulty)
    {
        var map = await LoadMap(hash);
        // Ranks are 1, 3, 5, 7 and 9: some maps don't use the usual names
        int rank = Array.IndexOf(Difficulties, difficulty) * 2 + 1;
        var found = map?.Difficulties.FirstOrDefault(d => d.Characteristic == mode
            && (d.BeatMap._difficulty == difficulty || d.BeatMap._difficultyRank == rank));
        if (found == null) return null;
        return new CachedMap(found.Data, mode, difficulty, map!.Info._beatsPerMinute, map.Info._songName ?? "", map.Info._levelAuthorName ?? "");
    }

    private async Task<BeatmapV3?> LoadMap(string hash)
    {
        string zipName = hash.ToLowerInvariant() + ".zip";
        foreach (string folder in folders)
        {
            foreach (string name in new[] { hash.ToLowerInvariant(), hash.ToUpperInvariant() })
            {
                string mapFolder = Path.Combine(folder, name);
                if (Directory.Exists(mapFolder)) return new Parse().TryLoadPath(mapFolder);
            }
            string zip = Path.Combine(folder, zipName);
            if (File.Exists(zip)) return LoadZip(await File.ReadAllBytesAsync(zip));
        }

        try
        {
            var bytes = await Http.GetByteArrayAsync($"https://r2cdn.beatsaver.com/{zipName}");
            Directory.CreateDirectory(folders[0]);
            await File.WriteAllBytesAsync(Path.Combine(folders[0], zipName), bytes);
            return LoadZip(bytes);
        }
        catch (Exception e)
        {
            Console.WriteLine($"Map {hash}: download failed ({e.Message})");
            return null;
        }
    }

    private static BeatmapV3? LoadZip(byte[] zip) => new Parse().TryLoadZip(new MemoryStream(zip));
}
