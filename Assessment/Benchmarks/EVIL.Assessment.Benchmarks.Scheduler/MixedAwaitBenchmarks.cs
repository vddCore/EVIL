namespace EVIL.Assessment.Benchmarks.Scheduler;

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.TranslationEngine;

internal sealed class MixedAwaitBenchmarks
{
    private readonly SchedulerBenchmarkOptions _options;

    public MixedAwaitBenchmarks(SchedulerBenchmarkOptions options)
    {
        _options = options;
    }

    public void Run()
    {
        foreach (var runnableFiberCount in new[] { 1, 8 })
        {
            foreach (var waitingFiberCount in new[] { 100, 1000 })
            {
                for (var repetition = 1; repetition <= _options.Repetitions; repetition++)
                {
                    WriteResult(runnableFiberCount, waitingFiberCount, repetition);
                }
            }
        }
    }

    private void WriteResult(int runnableFiberCount, int waitingFiberCount, int repetition)
    {
        var vm = new VirtualMachine();
        var chunk = new Compiler().Compile(
            "fn work() { while (true) { } } fn parent() { } fn complete() { }",
            "scheduler_mixed_await.vil"
        );
        var runnableFibers = new Fiber[runnableFiberCount];

        for (var i = 0; i < runnableFibers.Length; i++)
        {
            runnableFibers[i] = SchedulerBenchmarkSupport.CreatePausedFiber(
                vm,
                _options.ProcessingBatchQuantum
            );
            runnableFibers[i].Schedule(chunk["work"]!, false);
        }

        var target = SchedulerBenchmarkSupport.CreatePausedFiber(
            vm,
            _options.ProcessingBatchQuantum
        );
        var waitingFibers = new Fiber[waitingFiberCount];

        for (var i = 0; i < waitingFibers.Length; i++)
        {
            waitingFibers[i] = SchedulerBenchmarkSupport.CreatePausedFiber(
                vm,
                _options.ProcessingBatchQuantum
            );
            waitingFibers[i].Schedule(chunk["parent"]!, false);
            waitingFibers[i].WaitFor(target);
        }

        var schedulerThread = SchedulerBenchmarkSupport.StartScheduler(vm);

        try
        {
            for (var i = 0; i < runnableFibers.Length; i++)
            {
                runnableFibers[i].Resume();
            }

            Thread.Sleep(TimeSpan.FromMilliseconds(250));

            var workload = $"runnable_{runnableFiberCount}_waiting_{waitingFiberCount}";
            using var process = Process.GetCurrentProcess();
            process.Refresh();
            var cpuStart = process.TotalProcessorTime;
            var allocationStart = GC.GetTotalAllocatedBytes(true);
            var wall = Stopwatch.StartNew();
            Thread.Sleep(_options.Duration);
            wall.Stop();
            process.Refresh();

            var cpu = process.TotalProcessorTime - cpuStart;
            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            BenchmarkResultWriter.WriteRow(
                "mixed_await_polling",
                workload,
                runnableFiberCount + waitingFiberCount + 1,
                repetition,
                wall.Elapsed.TotalMilliseconds,
                cpu.TotalMilliseconds,
                cpu.TotalMilliseconds / wall.Elapsed.TotalMilliseconds * 100,
                allocatedBytes,
                null,
                null,
                null
            );

            process.Refresh();
            var wakeCpuStart = process.TotalProcessorTime;
            var wakeAllocationStart = GC.GetTotalAllocatedBytes(true);
            var wakeStartedAt = Stopwatch.GetTimestamp();

            target.Schedule(chunk["complete"]!, false);
            target.Resume();

            if (!SpinWait.SpinUntil(
                    () => vm.Scheduler.Fibers.Count == runnableFiberCount + 1,
                    SchedulerBenchmarkSupport.StartupTimeout
                ))
            {
                var registryStates = string.Join(",",
                    vm.Scheduler.Fibers.Entries.Select(entry => $"{entry.Key}:{entry.Value.State}"));
                throw new TimeoutException(
                    $"The mixed-await wake cycle stalled: target={target.State}, " +
                    $"waiter={waitingFibers[0].State}, dependencies={waitingFibers[0].WaitingFor.Count}, " +
                    $"runnable={runnableFibers[0].State}, registry={registryStates}."
                );
            }

            var wakeLatency = Stopwatch.GetElapsedTime(wakeStartedAt).TotalMicroseconds;
            process.Refresh();

            var wakeCpu = process.TotalProcessorTime - wakeCpuStart;
            var wakeAllocatedBytes = GC.GetTotalAllocatedBytes() - wakeAllocationStart;

            BenchmarkResultWriter.WriteRow(
                "mixed_await_wake_cycle",
                workload,
                runnableFiberCount + waitingFiberCount + 1,
                repetition,
                wakeLatency / 1000,
                wakeCpu.TotalMilliseconds,
                wakeCpu.TotalMilliseconds / (wakeLatency / 1000) * 100,
                wakeAllocatedBytes,
                null,
                wakeLatency,
                wakeLatency
            );
        }
        finally
        {
            SchedulerBenchmarkSupport.StopScheduler(vm, schedulerThread);
        }
    }
}