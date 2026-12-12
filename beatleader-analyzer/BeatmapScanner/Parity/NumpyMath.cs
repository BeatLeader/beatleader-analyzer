#nullable enable
using System.Linq;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>
/// Sums and means of float32 arrays as numpy does them (pairwise summation). Some inputs of the trees are averages, and
/// their thresholds are exact values of the training, so the results have to be the same to the last bit.
/// </summary>
internal static class NumpyMath
{
    private const int Lanes = 8;
    private const int BlockSize = 128;

    public static float Sum(float[] values) => Sum(values, 0, values.Length);

    public static float Mean(float[] values) => Sum(values) / values.Length;

    private static float Sum(float[] values, int start, int count)
    {
        if (count < Lanes)
        {
            float sum = -0.0f;
            for (int i = 0; i < count; i++) sum += values[start + i];
            return sum;
        }
        if (count > BlockSize)
        {
            int half = count / 2;
            half -= half % Lanes;
            return Sum(values, start, half) + Sum(values, start + half, count - half);
        }

        var lanes = values.Skip(start).Take(Lanes).ToArray();
        int next = Lanes;
        for (; next < count - count % Lanes; next += Lanes)
        {
            for (int lane = 0; lane < Lanes; lane++) lanes[lane] += values[start + next + lane];
        }
        float total = ((lanes[0] + lanes[1]) + (lanes[2] + lanes[3])) + ((lanes[4] + lanes[5]) + (lanes[6] + lanes[7]));
        for (; next < count; next++) total += values[start + next];
        return total;
    }
}
