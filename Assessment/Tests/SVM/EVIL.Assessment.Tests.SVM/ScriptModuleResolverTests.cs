namespace EVIL.Assessment.Tests.SVM;

using System;
using System.Threading.Tasks;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.Concurrency;
using EVIL.VM.VIK.Scripting;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class ScriptModuleResolverTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(5);

    [Test]
    public async Task Use_InvokesResolverAndBindsItsModuleValue()
    {
        var module = new Table();
        var resolver = new CapturingResolver(_ => new DynamicValue(module));
        var vm = new VirtualMachine { ScriptModuleResolver = resolver };
        Exception? crash = null;
        var fiber = vm.Scheduler.CreateFiber(false, (_, exception) => crash = exception);
        var chunk = new Compiler().Compile(
            "use \"logical.module\" as imported; result = imported;",
            "requesting-unit.vil"
        );

        await RunChunkAsync(vm, fiber, chunk);

        fiber.State.ShouldBe(FiberState.Finished);
        crash.ShouldBeNull();
        resolver.LastRequest.ShouldNotBeNull();
        resolver.LastRequest.Value.Specifier.ShouldBe("logical.module");
        resolver.LastRequest.Value.RequestingTranslationUnit.ShouldBe("requesting-unit.vil");
        vm.Global["result"].Table.ShouldBeSameAs(module);
    }

    [Test]
    public async Task Use_WithoutAlias_InvokesResolverAndDiscardsItsModuleValue()
    {
        var resolver = new CapturingResolver(_ => new DynamicValue(new Table()));
        var vm = new VirtualMachine { ScriptModuleResolver = resolver };
        Exception? crash = null;
        var fiber = vm.Scheduler.CreateFiber(false, (_, exception) => crash = exception);
        var chunk = new Compiler().Compile(
            "use \"logical.module\"; result = 42;",
            "requesting-unit.vil"
        );

        await RunChunkAsync(vm, fiber, chunk);

        fiber.State.ShouldBe(FiberState.Finished);
        crash.ShouldBeNull();
        resolver.LastRequest.ShouldNotBeNull();
        resolver.LastRequest.Value.Specifier.ShouldBe("logical.module");
        vm.Global["result"].Number.ShouldBe(42);
    }

    [Test]
    public async Task Use_WhenResolverFails_PropagatesFailureThroughFiberCrash()
    {
        var expectedException = new InvalidOperationException("resolver failure");
        var resolver = new CapturingResolver(_ => throw expectedException);
        var vm = new VirtualMachine { ScriptModuleResolver = resolver };
        Exception? observedException = null;
        var fiber = vm.Scheduler.CreateFiber(false, (_, exception) => observedException = exception);
        var chunk = new Compiler().Compile(
            "use \"missing.module\" as missing;",
            "failure-unit.vil"
        );

        await RunChunkAsync(vm, fiber, chunk);

        fiber.State.ShouldBe(FiberState.Crashed);
        observedException.ShouldBeSameAs(expectedException);
        resolver.LastRequest.ShouldNotBeNull();
    }

    private static async Task RunChunkAsync(VirtualMachine vm, Fiber fiber, Chunk chunk)
    {
        var schedulerTask = Task.Run(vm.Scheduler.Run);

        try
        {
            fiber.Schedule(chunk);
            await fiber.BlockUntilFinishedAsync().WaitAsync(TestTimeout);
        }
        finally
        {
            vm.Scheduler.Stop();
            await schedulerTask.WaitAsync(TestTimeout);
        }
    }

    private sealed class CapturingResolver(
        Func<ScriptModuleRequest, DynamicValue> resolve) : IScriptModuleResolver
    {
        public ScriptModuleRequest? LastRequest { get; private set; }

        public DynamicValue Resolve(ScriptModuleRequest request)
        {
            LastRequest = request;
            return resolve(request);
        }
    }
}