using Analyzer.BeatmapScanner.Data;
using beatleader_analyzer.BeatmapScanner.Data;
using System;
using System.Linq;
using static beatleader_analyzer.BeatmapScanner.Helper.Common;
using static beatleader_analyzer.BeatmapScanner.Helper.GridPosition;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>Direction of a swing and where the saber enters and leaves it.</summary>
internal static class SwingPath
{
    // How much single arrows bend towards the path from the previous swing, fitted on top players' replays: they cut arrows
    // close to the way they point and reach the next note with the arm. The bend is larger on fast swings, and small on the
    // same row, where the path runs sideways and would turn up and down streams into diagonals.
    private const double SameRowBend = 0.15;
    private const double RowChangeBend = 0.25;
    private const double RowChangeBendPerSwingPerSecond = 0.045;
    private const double RowChangeMinBend = 0.3;
    private const double RowChangeMaxBend = 0.85;

    public static void SetFromNotes(SwingData swing, bool strictAngles)
    {
        var head = swing.Cubes[0];
        var center = ToMeters(head.X, head.Y);
        swing.EntryPosition = EntryOf(center, head.Direction);

        var chain = swing.Cubes.FirstOrDefault(c => c.Chain);
        if (chain != null)
        {
            var (x, y) = ExitOf(ToMeters(chain.TailLine, chain.TailLayer), chain.TailDirection);
            swing.ExitPosition = (x * chain.Squish, y * chain.Squish);
        }
        else
        {
            swing.ExitPosition = ExitOf(center, head.Direction);
        }

        if (swing.Cubes.Count > 1) AimAtTail(swing, strictAngles);
    }

    /// <summary>
    /// Turns the swing towards the path from the previous swing's exit to its first note, within the arrow's tolerance.
    /// </summary>
    public static void BendTowardsPath(SwingData swing, SwingData previous, Modifiers modifiers)
    {
        var head = swing.Cubes[0];
        var center = ToMeters(head.X, head.Y);
        double deltaX = center.x - previous.ExitPosition.x;
        double deltaY = center.y - previous.ExitPosition.y;
        if (deltaX == 0 && deltaY == 0) return;

        double pathAngle = Math.Atan2(deltaY, deltaX) * 180.0 / Math.PI;
        if (pathAngle < 0) pathAngle += 360.0;

        // A path against the note but along the previous swing is read the other way round
        double bend = AngleDifference(head.Direction, pathAngle);
        bool alongPrevious = Math.Abs(AngleDifference(previous.Direction, pathAngle)) < 90;
        if (bend < -90 && alongPrevious) bend += 180;
        if (bend > 90 && alongPrevious) bend -= 180;

        bend = SoftClamp(bend, CutTolerance.Degrees(modifiers.StrictAngles), swing.SwingFrequency);
        if (swing.Cubes.Count == 1) bend *= SingleNoteBend(swing, previous);
        swing.Direction = Mod(swing.Direction + bend, 360);

        swing.EntryPosition = EntryOf(center, swing.Direction);
        if (head.Head && head.Pattern) AimAtTail(swing, modifiers.StrictAngles);
        else swing.ExitPosition = ExitOf(center, swing.Direction);
    }

    /// <summary>Sets the swing's direction: the saber enters its first note along it and leaves the last one.</summary>
    public static void SetDirection(SwingData swing, double direction)
    {
        double radians = ToRadians(direction);
        double cos = Math.Cos(radians), sin = Math.Sin(radians);
        double Along((double x, double y) note) => note.x * cos + note.y * sin;
        // The notes of a swing aren't always ordered along it
        var notes = swing.Cubes.Select(c => ToMeters(c.X, c.Y)).ToList();

        swing.Direction = direction;
        swing.EntryPosition = EntryOf(notes.OrderBy(Along).First(), direction);
        // A chain keeps its exit at its tail
        if (!swing.Cubes.Exists(c => c.Chain)) swing.ExitPosition = ExitOf(notes.OrderByDescending(Along).First(), direction);
    }

    // A swing with several notes goes halfway between its direction and the line from its first note to its last, within the
    // first arrow's tolerance
    private static void AimAtTail(SwingData swing, bool strictAngles)
    {
        var head = swing.Cubes[0];
        var tail = swing.Cubes[^1];
        double towardsTail = AngleToTail(head, tail, swing.Direction);
        double direction = Mod(swing.Direction + AngleDifference(swing.Direction, towardsTail) * 0.5, 360);
        if (!head.IsDot) direction = CutTolerance.Clamp(direction, head.Direction, strictAngles);

        swing.Direction = direction;
        swing.ExitPosition = ExitOf(ToMeters(tail.X, tail.Y), direction);
    }

    // The line between the notes, in whichever way is close to the swing's direction; that direction when neither is
    private static double AngleToTail(Cube head, Cube tail, double direction)
    {
        var from = ToMeters(head.X, head.Y);
        var to = ToMeters(tail.X, tail.Y);
        if (from == to) return direction;

        double angle = NoteAngles.Between(from, to);
        if (IsSameDir(angle, direction)) return angle;
        return IsSameDir(Reverse(angle), direction) ? Reverse(angle) : direction;
    }

    // Keeps the bend under the tolerance, sharper on fast swings: https://www.desmos.com/calculator/wal5fknd9f
    private static double SoftClamp(double bend, double tolerance, double swingsPerSecond)
    {
        // https://www.desmos.com/calculator/cxt6aehw0h
        double sharpness = Math.Clamp(0.05 * swingsPerSecond * swingsPerSecond + 0.25 * swingsPerSecond + 1.2, 1.5, 15.0);
        return tolerance * bend / Math.Pow(Math.Pow(Math.Abs(bend), sharpness) + Math.Pow(tolerance, sharpness), 1 / sharpness);
    }

    private static double SingleNoteBend(SwingData swing, SwingData previous)
    {
        if (swing.Cubes[0].Y == previous.Cubes[^1].Y) return SameRowBend;
        return Math.Clamp(RowChangeBend + RowChangeBendPerSwingPerSecond * swing.SwingFrequency, RowChangeMinBend, RowChangeMaxBend);
    }
}
