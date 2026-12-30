# Pass and tech ratings

Where the constants of `PassRating`, `TechRating` and `SwingDifficulty` come from. Changing the difficulty of the swings or
the windows changes the scale of both ratings: recalibrate them after (last section).

## Swing difficulty

    speed      = swings per second x distance factor x speed modifier
    stress     = (0.05 x angle strain + 0.3 x repositioning + 0.2 x rotation) x distance factor
    difficulty = speed x low speed factor x stress factor x buffs

- The distance factor is `1 + d / (d + 1)`, d being the distance between the entries of two swings. The first versions had
  2.668 instead of the second 1, which made the distance almost irrelevant and underpaid maps with long hit distances. Lower
  values than 1 overrate tech maps.
- A reset counts as two swings in the same time (`SwingCreation` doubles its frequency), except when that makes it faster
  than anything else in the map: it's then probably a wrong prediction.
- Both hands: a burst played while the other hand keeps playing is harder than with the other hand resting, but the other
  hand's slow notes lower the averages of the windows. The x1.1 buff makes up for it.
- Walls were fitted on fail rates from attempts: crouches (x2) are much harder than dodges (x1.1).

## Notes of one swing

`NoteGrouping` groups notes by the time between them, with limits from the replays of 8,100 maps:

| | Hit in one swing by top players | Limit |
| --- | --- | --- |
| An arrow, then a note along its direction | 98% up to 0.07 s, none from 0.075 s | 0.07 s |
| A dot first | most up to 0.055 s, 3 to 30% at 0.06-0.07 s | 0.055 s |
| Anything else | all up to 0.02 s | 0.02 s |

The limit was a distance (1.3 m of NJS x time), so the sliders of a map changed with its NJS.

## Pass

Average of the hardest 4, 8, 16 and 32 seconds of the map, times the hand balance, the linear bonus and a scale.

- **Seconds, not swings.** Windows of a number of swings last only a few seconds on fast maps, so short bursts set their
  pass. Much longer windows overrate long dense streams and underrate speed maps with peaks.
- **Density.** Each window counts `(swings per second / 8)^0.25`, 1 at most: a stretch with rests is easier than one with
  the same swings without them. Without the cap, long dense streams are overrated.
- **Maps shorter than a window**: the rest of the window counts as rest.
- **One hand nerf** (`OneHandNerf`): tuned so OneSaber maps are worth as much as Standard maps of the same stars. It depends
  on how one-handed the pass is, so Standard maps with one-handed parts move too. History: 0.39, 0.474 with the parity
  predictor, 0.343 with the parity model's directions. Retune it when the acc curve or the acc rating changes.
- **Linear bonus**: in a linear run every swing starts where the previous one ended, so it has almost no stress although
  the arm covers the whole height every time. Counting that movement as stress overrates moderately linear maps, hence a
  bonus on the share of linear swings above 30%. History: slope 0.375, 0.15 since the parity model finds more of them.
- **Scale**: gives ranked maps the same median and top pass as before a change. 0.7115 before the angle strain became
  linear, 0.6917 since.

## Tech

    swing tech = (angle strain^1.25 + 6 x rotation^1.25) x (1 - e^(-swings per second / 8))^2      (half of it for resets,
                 a tenth of it for linear swings)
    tech       = 25.3 x average of the top half of the swings

- Only wrist work counts. Repositioning is arm movement and belongs to pass: without it, tech fits better how much players'
  acc drops below the Acc AI's prediction.
- Angle strain and rotation each make about half of the tech of the hardest swings.
- Resets count half: players don't see them as tech, and reset maps would have the top tech ratings.
- The powers spread the top of the tech ratings. They were 1 and 1.5, and 2 and 1.5 before that.
- Speed: each swing's wrist work counts with the time the hand has for it (the gap to its previous swing, in real time, so
  speed modifiers raise it). It replaced a factor of the whole map's pass, `1 - 1.25408^-pass`, on two problems: a slow map
  with a lot of tech could end up above a fast one with the same tech, and one fast section raised the pass, and so the tech of
  every swing of the map, even with no tech in it.
- Speed reference 8 and power 2, from a sweep on portaBLe's Balance Goals with the tech level matched each time (median tech
  of the 6+ star maps). The reference barely matters (5 to 24). The power does: higher, tech-heavy maps' ceiling and the
  progression of pp with stars improve, but the top stars pay more and easy maps lose their tech. 2 is the highest that keeps
  the 6-13 star ceiling within 3%. Against the pass factor: tech-heavy -3.0% -> -1.8% against maps of the same stars,
  progression 0.543 -> 0.561, 6-13 star ceiling 2.2% -> 2.7% off, acc-heavy -2.8% -> -4.0%. Power 1 lost on tech-heavy maps
  and progression; 0.5 on nearly everything.
- Linear swings (straight back along the previous swing, after a linear one) keep a tenth of their wrist work
  (`LinearWeight`). A vertical swing is 22.5 degrees off the neutral angle, so a stream keeps a small strain at one angle, and
  the speed weight made it 76-81% of the tech of fast linear maps (Saw-Saw. Expert+ 3.36 -> 7.75). With 0.1: 3.22, balance
  about the same; 0.25 still left it at 4.06.
- The scale has no effect on the balance by itself: tech pp is proportional to it, and RatingAPI's `PpFormula.TechWeight`
  follows it. 6, then 22 with the speed weight: the 89th percentile stays at 7.05; the median goes 4.28 -> 3.80, the 99th
  11.53 -> 12.28. 25.3 with the linear weight, for the same median tech of the 6+ star maps.
- Power 2 -> 1.5, scale 25.3 -> 18.1 (2026-12-30): against prod's tech (pass factor), power 2 gave 0.72 of it under 2 notes per
  second and 1.16 over 8 (GET GET DOWN ExpertPlus 16.77 -> 9.94), and a wider scale (10th / 99th percentile 1.44 / 13.1 against
  1.93 / 11.5). 1.5 with prod's median (4.30): 1.03 / 0.99 / 1.00 / 1.04 from 3 to 8 notes per second, 1.30 under 2, 1.13 over 8,
  rank correlation with prod 0.935 -> 0.954, GET GET DOWN 12.44. Power 1 / 0.5 gave slow maps 2.2 / 3.8 times prod's tech and the
  top 100's progression 0.584 -> 0.512 / 0.472 (1.5: 0.573); a speed reference of 5, or Power 0.9 to pull in the top, did worse.
- Scale 18.1 -> 13.92, with RatingAPI's `PpFormula.TechWeight` 4.0961 -> 5.325 (the same tech pp): the top tech map at prod's
  level, SONG REQUEST ExpertPlus 21.84 -> 16.8 (prod's top stasis 17.36), the median 3.31 (prod 4.28).
- `Power` and `Pivot` (off: power 1): the tech as Pivot x (tech / Pivot)^Power, to spread the low ratings and pull in the top
  ones. 0.8 around 6 gives the median 4.28 and top 18 of the pass factor's ratings.

## Sustained jumps

Godspeed's Expert was rated well over its Expert+ for the same jumps with other arrows. Players swing straight from note to
note in these runs, whatever the arrows, so `SustainedJumps` gives them that direction. It's limited to runs of 8 swings or more,
at most 0.2 s apart: with slower or shorter ones low difficulties lost most of their tech. Straight columns and rows are left
out (the tech of up and down streams rose by up to 44%), and arrows more than 30 degrees off the line (wide jumps with up
arrows gained a lot of tech).

## After a change

1. Rerate the maps and compare the median and top of the ratings with the previous ones. Correct `PassRating.Scale` and
   `TechRating.Scale`.
2. Check the balance in portaBLe: OneSaber against Standard (`OneHandNerf`), linear maps, then the acc reweighter.
3. Check that the median player keeps their pp.
