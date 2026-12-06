namespace EVIL.Assessment.Benchmarks.Scheduler;

using System;

internal static class BenchmarkStatistics
{
    public static double Percentile(double[] sortedValues, double percentile)
    {
        var index = (int)Math.Ceiling(percentile * sortedValues.Length) - 1;
        return sortedValues[Math.Clamp(index, 0, sortedValues.Length - 1)];
    }

    public static long MeasureRetainedManagedBytes()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        return GC.GetTotalMemory(true);
    }
}