namespace EVIL.Assessment.Tests.SVM.Debugger;

using System.Threading.Tasks;
using EVIL.Assessment.Tests.SVM.Debugger.Utilities;
using EVIL.Core.Diagnostics;
using EVIL.SVM.Debugger;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class InspectionFiberLifecycleTests
{
    [Test]
    public async Task Debugger_EvaluateInFrame_DoesNotLeaveTemporaryFibersRegistered()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);
        const string source = """
                            fn test_func(value) {
                                val result = value + 1;
                                ret result;
                            }

                            test_func(10);
                            """;
        var chunk = compiler.Compile(source, "inspection_fibers.vil");
        var registeredFiberCount = -1;

        session.AddBreakpoint(new SourceLocation("inspection_fibers.vil", 3, 0));
        session.OnStopped += (_, frame, _) =>
        {
            registeredFiberCount = vm.Scheduler.Fibers.Count;

            for (var i = 0; i < 50; i++)
            {
                session.EvaluateInFrame(frame, "value + 1").Number.ShouldBe(11);
            }

            vm.Scheduler.Fibers.Count.ShouldBe(registeredFiberCount);
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        vm.Scheduler.Fibers.Count.ShouldBeLessThanOrEqualTo(registeredFiberCount);
    }
}