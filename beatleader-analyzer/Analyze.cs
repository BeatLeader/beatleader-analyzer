using Analyzer.BeatmapScanner.Algorithm;
using beatleader_analyzer.BeatmapScanner.Data;
using Parser.Map;
using Parser.Map.Difficulty.V3.Base;
using System;
using System.Collections.Generic;
using System.Linq;

namespace beatleader_analyzer;

/// <summary>Entry point of the analyzer: pass, tech and swing data of parsed maps.</summary>
public class Analyze
{
    private const int MinNotes = 20;

    /// <summary>Rates one difficulty. Null when it has fewer than 20 notes or can't be rated.</summary>
    /// <param name="diff">Map data from Beatleader-Parser</param>
    /// <param name="characteristic">Difficulty characteristic (e.g. Standard)</param>
    /// <param name="difficulty">Difficulty name (e.g. ExpertPlus)</param>
    /// <param name="bpm">Initial map BPM</param>
    /// <param name="speedMult">BPM and NJS multiplier of the speed modifier</param>
    /// <param name="njsMult">NJS multiplier of custom modifiers</param>
    /// <param name="strictAngle">Strict Angles modifier</param>
    public Ratings GetRating(DifficultyV3 diff, string characteristic, string difficulty, float bpm, float speedMult = 1, float njsMult = 1, bool strictAngle = false)
    {
        try
        {
            return Rate(diff, characteristic, difficulty, bpm, speedMult, njsMult, strictAngle);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            return null;
        }
    }

    /// <summary>Rates every difficulty of a characteristic that has at least 20 notes. Null when one can't be rated.</summary>
    /// <param name="beatmap">Beatmap data from Beatleader-Parser</param>
    /// <param name="characteristic">Difficulty characteristic (e.g. Standard)</param>
    /// <param name="speedMult">BPM and NJS multiplier of the speed modifier</param>
    /// <param name="njsMult">NJS multiplier of custom modifiers</param>
    /// <param name="strictAngle">Strict Angles modifier</param>
    public List<Ratings> GetRating(BeatmapV3 beatmap, string characteristic, float speedMult = 1, float njsMult = 1, bool strictAngle = false)
    {
        try
        {
            return beatmap.Difficulties
                .Where(d => d.Characteristic == characteristic)
                .Select(d => Rate(d.Data, d.Characteristic, d.Difficulty, beatmap.Info._beatsPerMinute, speedMult, njsMult, strictAngle))
                .Where(rating => rating != null)
                .ToList();
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            return null;
        }
    }

    private static Ratings Rate(DifficultyV3 map, string characteristic, string difficulty, float bpm, float speedMult, float njsMult, bool strictAngle)
    {
        if (map.Notes.Count < MinNotes) return null;

        var modifiers = new Modifiers
        {
            BaseBpm = bpm,
            Speed = speedMult,
            Njs = njsMult,
            StrictAngles = strictAngle,
            MapVersion = map.Version ?? "",
        };
        var rating = AnalyzeMap.Rate(map, modifiers);
        rating.Characteristic = characteristic;
        rating.Difficulty = difficulty;
        return rating;
    }
}
