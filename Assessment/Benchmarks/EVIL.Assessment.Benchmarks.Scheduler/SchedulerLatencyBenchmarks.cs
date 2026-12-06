namespace EVIL.Assessment.Benchmarks.Scheduler;

using System;
using System.Diagnostics;
using System.Threading;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.TranslationEngine;

internal sealed class SchedulerLatencyBenchmarks
{
    private readonly SchedulerBenchmarkOptions _options;

    public SchedulerLatencyBenchmarks(SchedulerBenchmarkOptions options)
    {
        _options = options;
    }

    public void Run()
    {
        string[] workloads = [
            "schedule_to_completion",
            "schedule_to_parent_completion"
        ];

        foreach (var workload in workloads)
        {
            for (var repetition = 1; repetition <= _options.Repetitions; repetition++)
            {
                WriteResult(workload, repetition, SchedulerBenchmarkOptions.LatencySamples);
            }
        }
    }

    private void WriteResult(string workload, int repetition, int sampleCount)
    {
        var vm = new VirtualMachine();
        var chunk = new Compiler().Compile(
            "fn work() { }",
            "scheduler_latency.vil"
        )["work"]!;

        var fiberCountPerSample = workload == "schedule_to_completion" ? 1 : 2;
        var baseFiberCount = 1 + fiberCountPerSample * sampleCount;
        var crashCount = 0;
        var fibers = new Fiber[sampleCount];
        var targets = workload == "schedule_to_completion"
            ? null
            : new Fiber[sampleCount];

        for (var i = 0; i < sampleCount; i++)
        {
            fibers[i] = SchedulerBenchmarkSupport.CreatePausedFiber(
                vm,
                _options.ProcessingBatchQuantum,
                (_, _) => Interlocked.Increment(ref crashCount)
            );

            if (targets != null)
            {
                targets[i] = SchedulerBenchmarkSupport.CreatePausedFiber(
                    vm,
                    _options.ProcessingBatchQuantum
                );
                fibers[i].WaitFor(targets[i]);
            }
        }

        var warmupFiber = SchedulerBenchmarkSupport.CreatePausedFiber(
            vm,
            _options.ProcessingBatchQuantum
        );
        var schedulerThread = SchedulerBenchmarkSupport.StartScheduler(vm);
        var latencies = new double[sampleCount];

        try
        {
            warmupFiber.Schedule(chunk, false);
            warmupFiber.Resume();
            SchedulerBenchmarkSupport.WaitForFiberCount(vm, baseFiberCount);

            if (crashCount != 0)
            {
                throw new InvalidOperationException($"{crashCount} warmup fibers crashed.");
            }

            var allocationStart = GC.GetTotalAllocatedBytes(true);
            var wall = Stopwatch.StartNew();

            for (var i = 0; i < sampleCount; i++)
            {
                var startedAt = Stopwatch.GetTimestamp();

                if (targets == null)
                {
                    fibers[i].Schedule(chunk, false);
                    fibers[i].Resume();
                }
                else
                {
                    targets[i].Schedule(chunk, false);
                    targets[i].Resume();
                }

                SchedulerBenchmarkSupport.WaitForFiberCount(
                    vm,
                    baseFiberCount - fiberCountPerSample * (i + 1)
                );
                latencies[i] = Stopwatch.GetElapsedTime(startedAt).TotalMicroseconds;
            }

            wall.Stop();
            if (crashCount != 0)
            {
                throw new InvalidOperationException($"{crashCount} latency workload fibers crashed.");
            }

            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            Array.Sort(latencies);

            BenchmarkResultWriter.WriteRow(
                "latency",
                workload,
                workload == "schedule_to_completion" ? 1 : 2,
                repetition,
                wall.Elapsed.TotalMilliseconds,
                null,
                null,
                allocatedBytes,
                sampleCount / wall.Elapsed.TotalSeconds,
                BenchmarkStatistics.Percentile(latencies, 0.50),
                BenchmarkStatistics.Percentile(latencies, 0.95)
            );
        }
        finally
        {
            SchedulerBenchmarkSupport.StopScheduler(vm, schedulerThread);
        }
    }
}