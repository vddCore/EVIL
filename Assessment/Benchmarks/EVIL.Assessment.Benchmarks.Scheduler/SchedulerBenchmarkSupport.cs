namespace EVIL.Assessment.Benchmarks.Scheduler;

using System;
using System.Linq;
using System.Threading;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;
using EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;
using EVIL.VM.VIK.Concurrency;

internal static class SchedulerBenchmarkSupport
{
    public static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(10);

    public static void PrepareIdleFibers(VirtualMachine vm, string state, int fiberCount)
    {
        if (state == "paused")
        {
            for (var i = 0; i < fiberCount; i++)
            {
                var fiber = vm.Scheduler.CreateFiber(false);
                fiber.Resume();
                fiber.Yield();
            }

            return;
        }

        if (fiberCount == 0)
        {
            return;
        }

        var target = vm.Scheduler.CreateFiber(false);
        target.Resume();
        target.Yield();

        for (var i = 0; i < fiberCount; i++)
        {
            var fiber = vm.Scheduler.CreateFiber(false);
            fiber.WaitFor(target);
        }
    }

    public static Thread StartScheduler(VirtualMachine vm)
    {
        var thread = new Thread(vm.Scheduler.Run)
        {
            IsBackground = true,
            Name = "Scheduler benchmark"
        };
        thread.Start();

        if (!SpinWait.SpinUntil(() => vm.Scheduler.IsRunning, StartupTimeout))
        {
            vm.Scheduler.Stop();
            thread.Join(StartupTimeout);
            throw new TimeoutException("The scheduler did not start.");
        }

        return thread;
    }

    public static void StopScheduler(VirtualMachine vm, Thread thread)
    {
        vm.Scheduler.Stop();

        if (!thread.Join(StartupTimeout))
        {
            throw new TimeoutException("The scheduler did not stop.");
        }
    }

    public static Fiber CreatePausedFiber(
        VirtualMachine vm,
        ushort processingBatchQuantum,
        FiberCrashHandler? crashHandler = null)
    {
        var fiber = vm.Scheduler.CreateFiber(false, crashHandler);
        fiber.ProcessingBatchQuantum = processingBatchQuantum;
        fiber.Resume();
        fiber.Yield();

        return fiber;
    }

    public static void WaitForFiberCount(VirtualMachine vm, int expectedCount)
    {
        if (!SpinWait.SpinUntil(() => vm.Scheduler.Fibers.Count == expectedCount, StartupTimeout))
        {
            throw new TimeoutException($"The registry did not reach {expectedCount} fibers.");
        }
    }

    public static string DescribeCrash(Exception? exception)
    {
        if (exception is not UserUnhandledExceptionException userException)
        {
            return exception?.ToString() ?? "<unknown>";
        }

        var exceptionValue = userException.EvilExceptionObject;

        var exceptionMessage = exceptionValue.NativeObject switch
        {
            Error error => error.Message ?? "<no message>",
            string message => message,
            _ => "<unknown>"
        };

        var frameNames = userException.EvilStackTrace
            .OfType<ScriptStackFrame>()
            .Select(frame => frame.Chunk.Name);

        return $"{exceptionValue.Type}: {exceptionMessage}; " +
               $"stack=[{string.Join(", ", frameNames)}]";
    }
}