# Parity model

`BeatmapScanner/Parity` predicts how top players play a map: the parity (forehand or backhand) of every swing, the swings
they hit together, and the direction of their cuts. It's trained on replays of the top 10 players of each map, in
`paritymodel` of the beatsaber-replays-ai-2 repository.

| File | |
| --- | --- |
| `MlParityModel` | runs the steps below, applies the result to the notes, remembers the last maps |
| `ParitySwing`, `HandFrame` | the swings as the model sees them: the left hand is mirrored into a right hand |
| `GridWalls` | leaves out the walls out of the 4x3 grid |
| `ParityFeatures`, `SwingFeatures`, `ContextFeatures` | the model's inputs |
| `ParityNetwork` (`parity_nn.onnx`) | neural network that reads both hands: scores of the parities, of resets, of merged swings, and directions |
| `GradientBoostedTrees` (`parity_trees.gzbin`) | trees for the parity and the resets |
| `ParityDecoder` | the most likely parities of the whole hand from these scores |

`ParityPredictor` is the older model: a cheapest path with hand-fitted costs (`ParityCosts`). It's used for hands with a
single swing, and for everything when `ParityModel.Current` is null.

## Results

On 1,219 test maps that the model never saw, in wrong predictions on pairs of swings (does the parity alternate or not):
1,989 for `ParityPredictor`, 809 for the model. On the pairs where 90% of the players agree: 1,300 and 353. The mean error
of the directions went from 10.6 to 5.6 degrees.

The model doesn't know the NJS, so the same notes get the same swings at any NJS. An earlier version had it as an input and
was slightly better (782 wrong pairs, 5.1 degrees).

## Walls out of the grid

`MlParityModel.Predict` leaves out the walls that don't touch the 4x3 grid and cuts the others to its 4 columns
(`GridWalls`). The model was trained with all the walls: on the test maps, leaving these out changes no parity, and the mean
error of the directions goes from 5.636 to 5.634 degrees.

The walls of the outer columns stay. Leaving them out too makes it worse: 848 wrong pairs instead of 809, and still 868 (5.73
degrees) with a model trained without them.

`Evaluate` doesn't filter them, so `parityml-verify` still compares the same inputs as Python. If `dataset.py` filters them
too one day, move the filter to `Evaluate`.

## Same inputs in C# and Python

The trees compare inputs with exact values of the training, so the C# features have to be the same as Python's to the last
bit. That's why `NumpyMath` sums like numpy, `HandFrame` converts degrees like numpy, and numbers are rounded to 4 decimals
like in the training files. After any change of the features, or of `PreprocessNotes`, run the check below.

## Retraining

1. `Benchmark paritymaps <parity3 folder> <parity3-maps folder> --maps <map cache>` writes the maps as the analyzer groups
   them. Needed when the grouping of the notes changes.
2. Train and export as described in `paritymodel/README.md`.
3. Copy `parity_nn.onnx` and `parity_trees.bin.gz` (as `parity_trees.gzbin`) to `BeatmapScanner/Parity`.
4. `Benchmark parityml-verify <parity_reference.json.gz> <parity3-maps folder> --maps <map cache>`: no tree input, parity or
   merge may differ. The network's inputs and scores differ by about 1e-6.
5. `Benchmark paritybench <parity3-maps folder> --maps <map cache>` measures the speed (about 20 times slower than
   `ParityPredictor`).
6. Rerate and recalibrate the ratings ([ratings.md](ratings.md)).
