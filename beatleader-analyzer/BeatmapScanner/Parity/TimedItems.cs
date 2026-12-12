#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>Items sorted by time, to find those of a time range quickly.</summary>
internal sealed class TimedItems<T>
{
    private readonly T[] items;
    private readonly double[] times;

    public TimedItems(IEnumerable<T> source, Func<T, double> time)
    {
        items = source.OrderBy(time).ToArray();
        times = items.Select(time).ToArray();
    }

    /// <summary>Items with from &lt;= time &lt;= to, in time order</summary>
    public IEnumerable<T> Between(double from, double to)
    {
        for (int i = FirstFrom(from); i < items.Length && times[i] <= to; i++) yield return items[i];
    }

    /// <summary>Number of items at most <paramref name="distance"/> seconds away from a time</summary>
    public int CountNear(double time, double distance)
    {
        // Rounding can put an item just outside of [time - distance, time + distance]: the distance itself decides
        const double margin = 0.01;
        int count = 0;
        for (int i = FirstFrom(time - distance - margin); i < items.Length && times[i] <= time + distance + margin; i++)
        {
            if (Math.Abs(times[i] - time) <= distance) count++;
        }
        return count;
    }

    private int FirstFrom(double time)
    {
        int low = 0, high = times.Length;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (times[middle] < time) low = middle + 1;
            else high = middle;
        }
        return low;
    }
}
