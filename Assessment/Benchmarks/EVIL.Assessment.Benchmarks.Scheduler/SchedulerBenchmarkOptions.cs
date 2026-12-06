namespace EVIL.Assessment.Benchmarks.Scheduler;

using System;

internal sealed record SchedulerBenchmarkOptions(
    TimeSpan Duration,
    int Repetitions,
    ushort ProcessingBatchQuantum)
{
    public const int LatencySamples = 50;
    public const int IterationsPerFiber = 100_000;
    public const int CallInvocationsPerFiber = 100_000;
    public const int RecursiveDepth = 1_200;
    public const int RecursiveIterationsPerFiber = 10;
    public const int CompletionWaitIterations = 10_000;
    public const int EachOuterIterations = 10_000;
    public const int EachValuesPerIteration = 32;

    public static SchedulerBenchmarkOptions Parse(string[] args)
    {
        var duration = TimeSpan.FromSeconds(args.Length > 0 ? int.Parse(args[0]) : 1);
        var repetitions = args.Length > 1 ? int.Parse(args[1]) : 3;
        var processingBatchQuantum = args.Length > 2
            ? ushort.Parse(args[2])
            : (ushort)128;

        return new SchedulerBenchmarkOptions(duration, repetitions, processingBatchQuantum);
    }
}