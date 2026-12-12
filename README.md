# beatleader-analyzer

Rates Beat Saber maps: groups the notes into swings, finds the parity of every swing, and computes the map's pass and tech
ratings with its statistics (patterns, walls, resets...).

```csharp
var map = new Parse().TryLoadPath(folder);
List<Ratings> ratings = new Analyze().GetRating(map, "Standard");
```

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
- `Benchmark`: HTML reports of a map's swings, speed benchmark and the parity model's tools. Run it without arguments for
  the list of commands.
- `Parser`: submodule that reads the maps
