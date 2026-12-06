namespace EVIL.Assessment.Benchmarks.Scheduler;

using System;
using System.Diagnostics;
using System.Threading;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.TranslationEngine;

internal sealed class IdleAndActiveBenchmarks
{
    private readonly SchedulerBenchmarkOptions _options;

    public IdleAndActiveBenchmarks(SchedulerBenchmarkOptions options)
    {
        _options = options;
    }

    public void Run()
    {
        foreach (var state in new[] { "paused", "awaiting" })
        {
            foreach (var fiberCount in new[] { 0, 100, 1000 })
            {
                for (var repetition = 1; repetition <= _options.Repetitions; repetition++)
                {
                    WriteIdleResult(state, fiberCount, repetition);
                }
            }
        }

        foreach (var activeFiberCount in new[] { 1, 8 })
        {
            for (var repetition = 1; repetition <= _options.Repetitions; repetition++)
            {
                WriteActiveResult(activeFiberCount, repetition);
            }
        }
    }

    private void WriteIdleResult(string state, int fiberCount, int repetition)
    {
        var vm = new VirtualMachine();
        SchedulerBenchmarkSupport.PrepareIdleFibers(vm, state, fiberCount);
        var schedulerThread = SchedulerBenchmarkSupport.StartScheduler(vm);

        try
        {
            Thread.Sleep(TimeSpan.FromMilliseconds(250));

            using var process = Process.GetCurrentProcess();
            process.Refresh();
            var cpuStart = process.TotalProcessorTime;
            var allocationStart = GC.GetTotalAllocatedBytes();
            var wall = Stopwatch.StartNew();
            Thread.Sleep(_options.Duration);
            wall.Stop();
            process.Refresh();

            var cpu = process.TotalProcessorTime - cpuStart;
            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            var retainedManagedHeapBytes = BenchmarkStatistics.MeasureRetainedManagedBytes();
            BenchmarkResultWriter.WriteRow(
                "idle_cpu",
                state,
                fiberCount,
                repetition,
                wall.Elapsed.TotalMilliseconds,
                cpu.TotalMilliseconds,
                cpu.TotalMilliseconds / wall.Elapsed.TotalMilliseconds * 100,
                allocatedBytes,
                null,
                null,
                null,
                retainedManagedHeapBytes
            );
        }
        finally
        {
            SchedulerBenchmarkSupport.StopScheduler(vm, schedulerThread);
        }
    }

    private void WriteActiveResult(int fiberCount, int repetition)
    {
        var vm = new VirtualMachine();
        var compiler = new Compiler();

        var workChunk = compiler.Compile(
            $"fn work() {{ rw val i = 0; while (i < {SchedulerBenchmarkOptions.IterationsPerFiber}) {{ i += 1; }} }}",
            "scheduler_active.vil"
        )["work"]!;

        var crashCount = 0;
        var fibers = new Fiber[fiberCount];

        for (var i = 0; i < fibers.Length; i++)
        {
            fibers[i] = SchedulerBenchmarkSupport.CreatePausedFiber(
                vm,
                _options.ProcessingBatchQuantum,
                (_, _) => Interlocked.Increment(ref crashCount)
            );
        }

        var warmupFiber = SchedulerBenchmarkSupport.CreatePausedFiber(
            vm,
            _options.ProcessingBatchQuantum
        );
        var schedulerThread = SchedulerBenchmarkSupport.StartScheduler(vm);

        try
        {
            warmupFiber.Schedule(workChunk, false);
            warmupFiber.Resume();
            SchedulerBenchmarkSupport.WaitForFiberCount(vm, fiberCount + 1);
            if (crashCount != 0)
            {
                throw new InvalidOperationException($"{crashCount} warmup fibers crashed.");
            }

            var allocationStart = GC.GetTotalAllocatedBytes(true);

            using var process = Process.GetCurrentProcess();
            process.Refresh();

            var cpuStart = process.TotalProcessorTime;
            var wall = Stopwatch.StartNew();

            for (var i = 0; i < fibers.Length; i++)
            {
                fibers[i].Schedule(workChunk, false);
                fibers[i].Resume();
            }

            SchedulerBenchmarkSupport.WaitForFiberCount(vm, 1);
            if (crashCount != 0)
            {
                throw new InvalidOperationException($"{crashCount} active fibers crashed.");
            }

            wall.Stop();
            process.Refresh();

            var cpu = process.TotalProcessorTime - cpuStart;
            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            var operations = (double)fiberCount * SchedulerBenchmarkOptions.IterationsPerFiber;
            var retainedManagedHeapBytes = BenchmarkStatistics.MeasureRetainedManagedBytes();

            BenchmarkResultWriter.WriteRow(
                "active_throughput",
                "loop_iterations",
                fiberCount,
                repetition,
                wall.Elapsed.TotalMilliseconds,
                cpu.TotalMilliseconds,
                null,
                allocatedBytes,
                operations / wall.Elapsed.TotalSeconds,
                null,
                null,
                retainedManagedHeapBytes
            );
        }
        finally
        {
            SchedulerBenchmarkSupport.StopScheduler(vm, schedulerThread);
        }
    }
}