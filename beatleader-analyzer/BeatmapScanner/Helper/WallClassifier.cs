using Parser.Map.Difficulty.V3.Grid;
using System.Collections.Generic;
using System.Linq;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>The dodges and crouches that a map's walls ask for (walls that make one action are merged).</summary>
internal record WallActions(List<Wall> Dodges, List<Wall> Crouches)
{
    /// <summary>Seconds spent dodging, with the time to come back</summary>
    public float DodgeDuration => Dodges.Aggregate(0f, (sum, wall) => sum + (wall.DurationInSeconds + WallClassifier.DodgeRecovery));
    public float CrouchDuration => Crouches.Aggregate(0f, (sum, wall) => sum + (wall.DurationInSeconds + WallClassifier.CrouchRecovery));
}

/// <summary>
/// Follows the player through the walls: only those on the two center lanes make them move. They dodge to the side when one
/// lane is blocked, and crouch under overhead walls that cover both.
/// </summary>
internal class WallClassifier
{
    // Time to stand back in the middle after a wall
    public const float DodgeRecovery = 0.1f;
    public const float CrouchRecovery = 0.5f;
    // Walls closer than this are one action
    private const double MergeGap = 0.5;

    private enum Side { Left, Middle, Right, Out }

    private class Lane
    {
        public bool IsBlocked;
        /// <summary>Wall that blocks it, null after it's gone</summary>
        public Wall Wall;
    }

    private readonly List<Wall> dodges = [];
    private readonly List<Wall> crouches = [];
    private readonly Lane leftLane = new(), rightLane = new();
    private Side side = Side.Middle;
    private bool isCrouching;

    public static WallActions Classify(List<Wall> walls)
    {
        var classifier = new WallClassifier();
        foreach (var wall in (walls ?? []).OrderBy(w => w.Seconds).ThenBy(w => w.y)) classifier.Add(wall);
        return new WallActions(classifier.dodges, classifier.crouches);
    }

    private void Add(Wall wall)
    {
        bool coversLeft = wall.x <= 1 && wall.x + wall.Width > 1;
        bool coversRight = wall.x <= 2 && wall.x + wall.Width > 2;
        LeaveOldWalls(wall.Seconds, coversLeft, coversRight);
        if (!coversLeft && !coversRight) return;

        bool isOverhead = wall.y == 2 && wall.Height > 0;
        bool coversBoth = (coversLeft || leftLane.IsBlocked) && (coversRight || rightLane.IsBlocked);
        Wall action;
        if (isOverhead && coversBoth)
        {
            Crouch(wall);
            action = crouches[^1];
        }
        else
        {
            Dodge(wall, coversLeft, coversRight);
            action = dodges.LastOrDefault();
        }
        if (coversLeft) Block(leftLane, action);
        if (coversRight) Block(rightLane, action);
    }

    private void LeaveOldWalls(float time, bool coversLeft, bool coversRight)
    {
        bool wasCrouching = isCrouching;
        bool IsOver(Lane lane) => lane.Wall != null && time > End(lane.Wall) + (wasCrouching ? CrouchRecovery : DodgeRecovery);

        bool leftIsOver = IsOver(leftLane), rightIsOver = IsOver(rightLane);
        if (leftIsOver && side == Side.Right) side = Side.Middle;
        if (rightIsOver && side == Side.Left) side = Side.Middle;
        if (leftIsOver || rightIsOver) isCrouching = false;

        if (leftIsOver && !coversLeft) Clear(leftLane);
        if (rightIsOver && !coversRight) Clear(rightLane);
        if (!leftLane.IsBlocked && !rightLane.IsBlocked) side = Side.Middle;
    }

    private void Crouch(Wall wall)
    {
        var lastDodge = dodges.LastOrDefault();
        var lastCrouch = crouches.LastOrDefault();
        if (lastDodge != null && lastDodge.y == 2 && IsSoonAfter(lastDodge, wall))
        {
            // The dodge of an overhead wall was the start of the crouch
            dodges.RemoveAt(dodges.Count - 1);
            crouches.Add(Extend(lastDodge, wall));
        }
        else if (lastCrouch != null && IsSoonAfter(lastCrouch, wall))
        {
            crouches[^1] = Extend(lastCrouch, wall);
        }
        else
        {
            crouches.Add(wall);
            isCrouching = true;
        }
    }

    private void Dodge(Wall wall, bool coversLeft, bool coversRight)
    {
        var lastDodge = dodges.LastOrDefault();
        bool isOnFreeSide = (coversLeft && side is Side.Right or Side.Out) || (coversRight && side is Side.Left or Side.Out);
        if (lastDodge != null && isOnFreeSide && IsSoonAfter(lastDodge, wall))
        {
            dodges[^1] = Extend(lastDodge, wall);
        }
        else if (side == Side.Middle || (side == Side.Right && coversRight) || (side == Side.Left && coversLeft))
        {
            dodges.Add(wall);
            side = coversLeft && coversRight ? Side.Out : coversLeft ? Side.Right : Side.Left;
        }
    }

    private static float End(Wall wall) => wall.Seconds + wall.DurationInSeconds;

    private static bool IsSoonAfter(Wall previous, Wall wall) => wall.Seconds - End(previous) < MergeGap;

    // The first wall, lasting until the end of the second, in place of the first one on the lanes
    private Wall Extend(Wall wall, Wall next)
    {
        var extended = new Wall
        {
            Beats = wall.Beats,
            Seconds = wall.Seconds,
            BpmTime = wall.BpmTime,
            DurationInSeconds = End(next) > End(wall) ? End(next) - wall.Seconds : wall.DurationInSeconds,
            x = wall.x,
            y = wall.y,
            Width = wall.Width,
            Height = wall.Height,
        };
        if (leftLane.Wall == wall) leftLane.Wall = extended;
        if (rightLane.Wall == wall) rightLane.Wall = extended;
        return extended;
    }

    private static void Block(Lane lane, Wall wall)
    {
        lane.IsBlocked = true;
        lane.Wall = wall;
    }

    private static void Clear(Lane lane)
    {
        lane.IsBlocked = false;
        lane.Wall = null;
    }
}
