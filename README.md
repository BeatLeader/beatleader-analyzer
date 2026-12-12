# beatleader-analyzer

Rates Beat Saber maps: groups the notes into swings, finds the parity of every swing, and computes the map's pass and tech
ratings with its statistics (patterns, walls, resets...).

## Setup

```
git submodule update --init --recursive
dotnet build -c Release
```

Needs the .NET 9 SDK or newer. The library targets net9.0 and netstandard2.1.

## Usage

```csharp
BeatmapV3 map = new Parse().TryLoadPath(folder);

// Every Standard difficulty
List<Ratings> all = new Analyze().GetRating(map, "Standard");

// One difficulty, with Faster Song
DifficultySet expertPlus = map.Difficulties.First(d => d.Characteristic == "Standard" && d.Difficulty == "ExpertPlus");
Ratings rating = new Analyze().GetRating(expertPlus.Data, "Standard", "ExpertPlus", map.Info._beatsPerMinute, speedMult: 1.2f);
Console.WriteLine($"Pass {rating.PassRating}, tech {rating.TechRating}, {rating.SwingData.Count} swings");
```

Difficulties with fewer than 20 notes aren't rated: they're left out of the list, and null on their own.

| In `Ratings` | |
| --- | --- |
| `PassRating`, `TechRating` | the ratings |
| `Statistics` | counts of swings, resets and patterns (stacks, windows, sliders...) |
| `SwingData` | every swing: notes, parity, directions, and what its difficulty and tech come from |
| `DodgeWalls`, `CrouchWalls` | the walls that make the player move |
| `LinearPercentage`, `MultiPercentage` | share of linear swings, and of swings with several notes |
| `PeakSustainedEBPM` | the fastest 4 swings in a row of a hand |
| `HitDistance`, `HardSwingRatio` | used by RatingAPI's acc rating |

## How a map is analyzed

`Algorithm/AnalyzeMap.cs` runs the steps:

| Step | Code |
| --- | --- |
| Notes and chains to cubes | `CubeCreation` |
| Notes hit in one swing, first direction of the dots | `PreprocessNotes`, `NoteGrouping`, `BombAvoidance` |
| Forehand or backhand, resets, swing directions | `Parity/MlParityModel` (neural network and trees), or `ParityPredictor` for tiny maps |
| Swings with their path and movement | `SwingCreation`, `SwingMovement`, `Helper/SwingPath` |
| Difficulty of every swing | `SwingDifficulty`, `SwingSpeed` |
| Ratings | `PassRating`, `TechRating` |
| Patterns, walls, counts | `MapStatistics`, `Helper/MultiNoteClassifier`, `Helper/WallClassifier` |

Angles are in degrees, counter-clockwise, 0 to the right. Positions are grid columns and rows, or meters (`GridPosition`).

- [docs/ratings.md](docs/ratings.md): the pass and tech formulas, and how their constants were chosen
- [docs/parity-model.md](docs/parity-model.md): the parity model, how to retrain it and to check it

## Projects

- `beatleader-analyzer`: the library
- `Benchmark`: reports and tools, below
- `Parser`: submodule that reads the maps ([README](Parser/README.md))

## Benchmark

```
dotnet run -c Release --project Benchmark -- <command>
```

Without a command (from an IDE), it lists them and asks for one. A `<map>` is a BeatSaver download link, a zip or a map folder.

| Command | What it does |
| --- | --- |
| `overview <map> [output.html]` | Report of the map's ratings, patterns, walls and hardest swings. Opens in the browser. |
| `swings <map> [output.html]` | Report of every swing, with the values behind its difficulty and tech. The place to look when a rating seems wrong. |
| `speed` | Speed and memory of the analyzer, with BenchmarkDotNet |
| `paritymaps <parity3 folder> <output folder>` | Writes the maps as the analyzer groups them, to train the parity model on |
| `parityml-verify <parity_reference.json.gz> <parity maps folder>` | Checks that the C# model gives the same results as the Python one |
| `paritybench <parity maps folder> [count]` | Time per map with and without the model, 200 maps by default |

| Option | |
| --- | --- |
| `--no-open` | doesn't open the report |
| `--maps <folder>[;<folder>...]` | where the parity commands find the maps (`maps` by default). Missing ones are downloaded into the first folder. |
| `--force` | `paritymaps`: writes the maps that are already there again |
