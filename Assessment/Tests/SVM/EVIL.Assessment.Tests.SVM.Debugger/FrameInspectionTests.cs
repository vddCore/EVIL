namespace EVIL.Assessment.Tests.SVM.Debugger;

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using EVIL.Assessment.Tests.SVM.Debugger.Utilities;
using EVIL.Core.Diagnostics;
using EVIL.SVM.Debugger;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class FrameInspectionTests
{
    [Test]
    public async Task Debugger_EvaluateInFrame_InspectsLocalsAndArguments()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var source = """

                     fn test_func(x, y) {
                         val z = 100;
                         val res = x + y + z;
                         ret res;
                     }

                     test_func(10, 20);

                     """;

        var chunk = compiler.Compile(source, "test_eval.vil");

        DynamicValue evalResult1 = DynamicValue.Nil;
        DynamicValue evalResult2 = DynamicValue.Nil;

        session.AddBreakpoint(new SourceLocation("test_eval.vil", 4, 0));
        session.OnStopped += (_, frame, _) =>
        {
            evalResult1 = session.EvaluateInFrame(frame, "x + y");
            evalResult2 = session.EvaluateInFrame(frame, "z * 2");
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        evalResult1.Number.ShouldBe(30);
        evalResult2.Number.ShouldBe(200);
    }

    [Test]
    public async Task Debugger_SetFrameLocal_MutatesVariableAtRuntime()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var source = """

                     fn run() {
                         rw val multiplier = 2;
                         val total = 10 * multiplier;
                         ret total;
                     }

                     final_result = run();

                     """;

        var chunk = compiler.Compile(source, "test_mutate.vil");

        session.AddBreakpoint(new SourceLocation("test_mutate.vil", 4, 0));
        session.OnStopped += (_, frame, _) =>
        {
            session.SetFrameLocal(frame, "multiplier", new DynamicValue(5));
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        var finalResult = vm.Global["final_result"];
        finalResult.Number.ShouldBe(50);
    }

    [Test]
    public async Task Debugger_GetFrameLocals_UsesDeclaredNamesAcrossLoopKinds()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var source = """
            val data = ["123"];
            each (rw val i, v : data) {
                val eachValue = v;
            }
            for (rw val forIndex = 0; forIndex < 1; forIndex++) {
                val forValue = forIndex;
            }
            rw val whileIndex = 0;
            while (whileIndex < 1) {
                val whileValue = whileIndex;
                whileIndex++;
            }
            rw val doIndex = 0;
            do {
                val doValue = doIndex;
                doIndex++;
            } while (doIndex < 1);
            """;

        var chunk = compiler.Compile(source, "loop_locals.vil");
        var localsAtStops = new List<IReadOnlyDictionary<string, DynamicValue>>();

        session.AddBreakpoint(new SourceLocation("loop_locals.vil", 3, 0));
        session.AddBreakpoint(new SourceLocation("loop_locals.vil", 6, 0));
        session.AddBreakpoint(new SourceLocation("loop_locals.vil", 10, 0));
        session.AddBreakpoint(new SourceLocation("loop_locals.vil", 15, 0));
        session.OnStopped += (_, frame, _) =>
        {
            localsAtStops.Add(session.GetFrameLocals(frame));
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        localsAtStops.Count.ShouldBe(4);
        localsAtStops[0].Keys.ShouldContain("i");
        localsAtStops[0].Keys.ShouldContain("v");
        localsAtStops[1].Keys.ShouldContain("forIndex");
        localsAtStops[2].Keys.ShouldContain("whileIndex");
        localsAtStops[3].Keys.ShouldContain("doIndex");
    }

    [Test]
    public async Task Debugger_GetFrameLocals_HidesCompilerTemporaryLocals()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var source = """
            val data = ["123"];
            val occurrences = {};
            each (rw val i, v : data) {
                occurrences[v]();
                occurrences[v]++;
            }
            io.println();
            """;

        var chunk = compiler.Compile(source, "temporary_locals.vil");
        using var serializedChunk = new MemoryStream();
        chunk.Serialize(serializedChunk);
        serializedChunk.Position = 0;
        using var deserializedChunk = Chunk.Deserialize(serializedChunk, out _, out _);
        deserializedChunk.DebugDatabase.IsLocalHidden(4).ShouldBeTrue();

        IReadOnlyDictionary<string, DynamicValue>? localsAtStop = null;
        var canSetTemporaryLocal = true;

        session.AddBreakpoint(new SourceLocation("temporary_locals.vil", 4, 0));
        session.OnExceptionThrown += (_, _) => session.Continue();
        session.OnStopped += (_, frame, _) =>
        {
            localsAtStop = session.GetFrameLocals(frame);
            canSetTemporaryLocal = session.TrySetFrameLocal(
                frame,
                "local_4",
                new DynamicValue(42)
            );
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        localsAtStop.ShouldNotBeNull();
        localsAtStop.Keys.ShouldBe(["data", "occurrences", "i", "v"]);
        canSetTemporaryLocal.ShouldBeFalse();
    }

}
