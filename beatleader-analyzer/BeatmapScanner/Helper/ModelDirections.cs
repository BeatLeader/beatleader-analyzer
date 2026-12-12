using Analyzer.BeatmapScanner.Data;

namespace beatleader_analyzer.BeatmapScanner.Helper;

/// <summary>
/// Gives the swings the direction that the parity model predicts (how top players cut them) instead of the one worked out
/// from the notes. Arrows stay within their cut tolerance.
/// </summary>
internal static class ModelDirections
{
    public static void Apply(SwingData swing, bool strictAngles)
    {
        var head = swing.Cubes[0];
        if (head.ModelDirection < 0) return;

        double direction = head.IsDot ? head.ModelDirection : CutTolerance.Clamp(head.ModelDirection, head.Direction, strictAngles);
        SwingPath.SetDirection(swing, direction);
    }
}
