namespace EVIL.Assessment.Benchmarks.Scheduler;

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Concurrency;

internal sealed class CompletionWaitBenchmarks
{
    private readonly SchedulerBenchmarkOptions _options;

    public CompletionWaitBenchmarks(SchedulerBenchmarkOptions options)
    {
        _options = options;
    }

    public async Task RunAsync()
    {
        string[] modes =
        [
            "async_polling_reference",
            "async_notification",
            "sync_polling_reference",
            "sync_notification"
        ];

        foreach (var waitMode in modes)
        {
            for (var repetition = 1; repetition <= _options.Repetitions; repetition++)
            {
                await WriteResultAsync(
                    waitMode,
                    repetition,
                    SchedulerBenchmarkOptions.LatencySamples,
                    SchedulerBenchmarkOptions.CompletionWaitIterations
                );
            }
        }
    }

    private async Task WriteResultAsync(
        string waitMode,
        int repetition,
        int sampleCount,
        int iterationsPerFiber)
    {
        var vm = new VirtualMachine();
        var source = $"fn work() {{ rw val i = 0; while (i < {iterationsPerFiber}) {{ i += 1; }} }}";
        var chunk = new Compiler().Compile(source, "scheduler_completion_wait.vil")["work"]!;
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
            await WaitForCompletionAsync(warmupFiber, waitMode);

            var allocationStart = GC.GetTotalAllocatedBytes(true);
            var wall = Stopwatch.StartNew();

            for (var i = 0; i < sampleCount; i++)
            {
                var fiber = vm.Scheduler.CreateFiber(false);
                var startedAt = Stopwatch.GetTimestamp();

                fiber.Schedule(chunk);
                await WaitForCompletionAsync(fiber, waitMode);
                latencies[i] = Stopwatch.GetElapsedTime(startedAt).TotalMicroseconds;
            }

            wall.Stop();
            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            Array.Sort(latencies);

            BenchmarkResultWriter.WriteRow(
                "completion_wait",
                waitMode,
                1,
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

    private static Task WaitForCompletionAsync(Fiber fiber, string waitMode)
    {
        var isAsync = waitMode.StartsWith("async_", StringComparison.Ordinal);
        var useNotification = waitMode.EndsWith("notification", StringComparison.Ordinal);

        if (isAsync)
        {
            return useNotification
                ? fiber.BlockUntilFinishedAsync()
                : WaitForCompletionByPollingAsync(fiber);
        }

        if (useNotification)
        {
            fiber.BlockUntilFinished();
        }
        else
        {
            WaitForCompletionByPolling(fiber);
        }

        return Task.CompletedTask;
    }

    private static async Task WaitForCompletionByPollingAsync(Fiber fiber)
    {
        while (fiber.State != FiberState.Finished && fiber.State != FiberState.Crashed)
        {
            await Task.Delay(1);
        }
    }

    private static void WaitForCompletionByPolling(Fiber fiber)
    {
        while (fiber.State != FiberState.Finished && fiber.State != FiberState.Crashed)
        {
            Thread.Sleep(1);
        }
    }
}