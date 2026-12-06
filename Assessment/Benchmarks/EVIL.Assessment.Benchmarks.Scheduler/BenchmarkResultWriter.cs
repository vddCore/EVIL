namespace EVIL.Assessment.Benchmarks.Scheduler;

using System;
using System.Globalization;
using System.Runtime;
using System.Runtime.InteropServices;

internal static class BenchmarkResultWriter
{
    public static void WriteMetadata(SchedulerBenchmarkOptions options)
    {
        Console.WriteLine($"# runtime={RuntimeInformation.FrameworkDescription}");
        Console.WriteLine($"# os={RuntimeInformation.OSDescription}");
        Console.WriteLine($"# processors={Environment.ProcessorCount}");
        Console.WriteLine($"# server_gc={GCSettings.IsServerGC}");
        Console.WriteLine($"# idle_duration_ms={options.Duration.TotalMilliseconds.ToString(CultureInfo.InvariantCulture)}");
        Console.WriteLine($"# repetitions={options.Repetitions}");
        Console.WriteLine($"# fiber_processing_batch_quantum={options.ProcessingBatchQuantum}");
        Console.WriteLine($"# active_iterations_per_fiber={SchedulerBenchmarkOptions.IterationsPerFiber}");
        Console.WriteLine($"# call_heavy_invocations_per_fiber={SchedulerBenchmarkOptions.CallInvocationsPerFiber}");
        Console.WriteLine($"# recursive_depth={SchedulerBenchmarkOptions.RecursiveDepth}");
        Console.WriteLine($"# recursive_iterations_per_fiber={SchedulerBenchmarkOptions.RecursiveIterationsPerFiber}");
        Console.WriteLine($"# each_outer_iterations_per_fiber={SchedulerBenchmarkOptions.EachOuterIterations}");
        Console.WriteLine($"# each_values_per_iteration={SchedulerBenchmarkOptions.EachValuesPerIteration}");
        Console.WriteLine($"# latency_samples_per_repetition={SchedulerBenchmarkOptions.LatencySamples}");
        Console.WriteLine($"# completion_wait_iterations={SchedulerBenchmarkOptions.CompletionWaitIterations}");
    }

    public static void WriteHeader()
    {
        Console.WriteLine("metric,workload,fiber_count,repetition,wall_ms,cpu_ms,cpu_percent,allocated_bytes,operations_per_second,p50_us,p95_us,retained_managed_heap_bytes");
    }

    public static void WriteRow(
        string metric,
        string workload,
        int fiberCount,
        int repetition,
        double wallMilliseconds,
        double? cpuMilliseconds,
        double? cpuPercent,
        long allocatedBytes,
        double? operationsPerSecond,
        double? p50Microseconds,
        double? p95Microseconds,
        long? retainedManagedHeapBytes = null)
    {
        Console.WriteLine(string.Join(",",
            metric,
            workload,
            fiberCount.ToString(CultureInfo.InvariantCulture),
            repetition.ToString(CultureInfo.InvariantCulture),
            Format(wallMilliseconds),
            Format(cpuMilliseconds),
            Format(cpuPercent),
            allocatedBytes.ToString(CultureInfo.InvariantCulture),
            Format(operationsPerSecond),
            Format(p50Microseconds),
            Format(p95Microseconds),
            retainedManagedHeapBytes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty
        ));
    }

    private static string Format(double? value)
        => value?.ToString("F3", CultureInfo.InvariantCulture) ?? string.Empty;
}