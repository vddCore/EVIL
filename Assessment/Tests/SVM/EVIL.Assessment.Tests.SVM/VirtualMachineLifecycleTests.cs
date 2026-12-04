namespace EVIL.Assessment.Tests.SVM;

using System;
using System.Threading;
using System.Threading.Tasks;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Concurrency;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class VirtualMachineLifecycleTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(5);

    [Test]
    public async Task Run_WithConcurrentSyncAndAsyncCalls_SharesRunnerAndStops()
    {
        var vm = new VirtualMachine();
        using var startBarrier = new Barrier(3);
        var runEntryTask = Task.Factory.StartNew(
            () =>
            {
                if (!startBarrier.SignalAndWait(TestTimeout))
                {
                    throw new TimeoutException("Run entry did not start concurrently.");
                }

                vm.Run();
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default
        );
        
        var runAsyncEntryTask = Task.Factory.StartNew(
            () =>
            {
                if (!startBarrier.SignalAndWait(TestTimeout))
                {
                    throw new TimeoutException("RunAsync entry did not start concurrently.");
                }

                return vm.RunAsync();
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default
        );

        if (!startBarrier.SignalAndWait(TestTimeout))
        {
            throw new TimeoutException("VM runner entry points did not start together.");
        }

        await Task.WhenAll(runEntryTask, runAsyncEntryTask).WaitAsync(TestTimeout);
        var runAsyncTask = await runAsyncEntryTask;
        Assert.That(vm.IsRunning, Is.True);

        vm.Run();
        var duplicateRunAsync = vm.RunAsync();
        await duplicateRunAsync.WaitAsync(TestTimeout);

        vm.Stop();
        await runAsyncTask.WaitAsync(TestTimeout);
        Assert.That(SpinWait.SpinUntil(() => !vm.IsRunning, TestTimeout), Is.True);
        Assert.That(vm.Scheduler.IsRunning, Is.False);

        var restartedTask = vm.RunAsync();
        Assert.That(vm.IsRunning, Is.True);
        vm.Stop();
        await restartedTask.WaitAsync(TestTimeout);
        Assert.That(vm.IsRunning, Is.False);
    }

    [Test]
    public async Task Scheduler_WithRepeatedlyFinishedNonImmuneFibers_RemovesThem()
    {
        const int fiberCount = 256;
        var vm = new VirtualMachine();
        var chunk = new Compiler().Compile("fn work() { }", "fiber_churn.vil")["work"]!;
        var initialFiberCount = vm.Scheduler.Fibers.Count;
        var schedulerTask = Task.Run(vm.Scheduler.Run);

        try
        {
            for (var i = 0; i < fiberCount; i++)
            {
                var fiber = vm.Scheduler.CreateFiber(false);
                var completion = fiber.BlockUntilFinishedAsync();
                fiber.Schedule(chunk);

                await completion.WaitAsync(TestTimeout);

                Assert.That(
                    SpinWait.SpinUntil(() => vm.Scheduler.Fibers.Count == initialFiberCount, TestTimeout),
                    Is.True,
                    $"Fiber {i} was retained after completion."
                );
                Assert.That(fiber.State, Is.EqualTo(FiberState.Finished));
            }
        }
        finally
        {
            vm.Scheduler.Stop();
            await schedulerTask.WaitAsync(TestTimeout);
        }
    }
    
}