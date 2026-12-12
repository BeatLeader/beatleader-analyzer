#nullable enable
using System;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>
/// Every hand is given to the model as a right hand: the left one is mirrored, with its columns, left and right arrows and
/// angles swapped.
/// </summary>
internal readonly record struct HandFrame(bool IsMirrored)
{
    private const int Dot = 8;
    private static readonly int[] MirroredCut = [0, 1, 3, 2, 5, 4, 7, 6, 8];

    public double Column(double column) => IsMirrored ? 3 - column : column;

    public double ColumnDistance(double columns) => IsMirrored ? -columns : columns;

    /// <summary>Cut direction, a dot when it isn't a known one</summary>
    public int Cut(int cut)
    {
        if (cut is < 0 or > Dot) return Dot;
        return IsMirrored ? MirroredCut[cut] : cut;
    }

    /// <summary>Its own inverse</summary>
    public double Angle(double degrees) => IsMirrored ? Mod360(180 - degrees) : degrees;

    public static double Mod360(double degrees) => ((degrees % 360) + 360) % 360;

    // As numpy: the trees split on the rounding noise of sines and cosines, so they have to be the same to the last bit
    public static double ToRadians(double degrees) => degrees * (Math.PI / 180);
    public static double ToDegrees(double radians) => radians * (180 / Math.PI);
}
