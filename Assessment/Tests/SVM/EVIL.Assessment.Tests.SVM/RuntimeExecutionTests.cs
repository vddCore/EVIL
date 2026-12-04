namespace EVIL.Assessment.Tests.SVM;

using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.Runtime;
using EVIL.SVM.TranslationEngine;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class RuntimeExecutionTests
{
    [Test]
    public async Task Run_WithBuiltinFunctions_ExecutesScriptSuccessfully()
    {
        var vm = new VirtualMachine();

        var runtime = new EvilRuntime(vm);
        runtime.RegisterBuiltInModules();
        runtime.RegisterBuiltInFunctions();

        var compiler = new Compiler();
        var chunk = compiler.Compile(
            "a = 0; while (a < 1000) { a += 1; } final_a = a;", "test.vil"
        );

        vm.MainFiber.Schedule(chunk);
        vm.Run();
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        vm.Global["final_a"].Number.ShouldBe(1000);
    }
}