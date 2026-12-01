namespace EVIL.Assessment.Tests.SVM.Debugger;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EVIL.Assessment.Tests.SVM.Debugger.Utilities;
using EVIL.Core.Diagnostics;
using EVIL.SVM.Debugger;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class SteppingTests
{
    [Test]
    public async Task Debugger_StepOver_StepsSequentialLines()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var source = """

                     val x = 10;
                     val y = 20;
                     val z = 30;

                     """;

        var chunk = compiler.Compile(source, "test_step_over.vil");

        var stoppedLocations = new List<SourceLocation>();

        session.AddBreakpoint(new SourceLocation("test_step_over.vil", 2, 0));
        session.OnStopped += (_, frame, _) =>
        {
            var location = frame.Chunk.DebugDatabase.GetLocationForIP((int)frame.IP);
            stoppedLocations.Add(location);

            if (stoppedLocations.Count < 3)
            {
                session.StepOver();
            }
            else
            {
                session.Continue();
            }
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        stoppedLocations.Count.ShouldBeGreaterThanOrEqualTo(2);
        stoppedLocations[0].Line.ShouldBe(2);
        stoppedLocations[1].Line.ShouldBe(3);
    }

    [Test]
    public async Task Debugger_StepOver_DoesNotStopOnUnexecutedElseBranch()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);
        var source = """
            val a = 0;
            if (a == 0) {
                io.println("blehh.");
            } else {
                io.println("???");
            }
            """;
        var chunk = compiler.Compile(source, "test_if_else_step_over.vil");
        var stoppedLocations = new List<SourceLocation>();

        session.AddBreakpoint(new SourceLocation("test_if_else_step_over.vil", 2, 0));
        session.OnStopped += (_, frame, _) =>
        {
            stoppedLocations.Add(frame.Chunk.DebugDatabase.GetLocationForIP((int)frame.IP));
            if (stoppedLocations.Count < 8)
            {
                session.StepOver();
            }
            else
            {
                session.Continue();
            }
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        stoppedLocations.Select(location => location.Line).ShouldBe([2, 3]);
    }

    [Test]
    public async Task Debugger_StepOver_DoesNotStopOnSkippedWhileBody()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);
        var source = """
            while (false) {
                io.println("unreachable");
            }
            """;
        var chunk = compiler.Compile(source, "test_while_step_over.vil");
        var stoppedLocations = new List<SourceLocation>();

        session.AddBreakpoint(new SourceLocation("test_while_step_over.vil", 1, 0));
        session.OnStopped += (_, frame, _) =>
        {
            stoppedLocations.Add(frame.Chunk.DebugDatabase.GetLocationForIP((int)frame.IP));
            session.StepOver();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        stoppedLocations.Select(location => location.Line).ShouldBe([1]);
    }

    [Test]
    public async Task Debugger_StepOver_DoesNotStopOnSkippedEachBody()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);
        var source = """
            val data = [];
            each (rw val i, v : data) {
                io.println("unreachable");
            }
            """;
        var chunk = compiler.Compile(source, "test_each_step_over.vil");
        var stoppedLocations = new List<SourceLocation>();

        session.AddBreakpoint(new SourceLocation("test_each_step_over.vil", 2, 0));
        session.OnStopped += (_, frame, _) =>
        {
            stoppedLocations.Add(frame.Chunk.DebugDatabase.GetLocationForIP((int)frame.IP));
            session.StepOver();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        stoppedLocations.Select(location => location.Line).ShouldBe([2]);
    }

    [Test]
    public async Task Debugger_StepInstruction_CrossesSchedulerSliceBoundary()
    {
        const int instructionStepCount = 40;
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);
        var source = string.Join(
            "\n",
            Enumerable.Range(0, 48).Select(index => $"val value{index} = {index};")
        );
        var chunk = compiler.Compile(source, "test_step_instruction_slice.vil");
        var instructionPointers = new List<int>();

        session.OnStopped += (_, frame, _) =>
        {
            instructionPointers.Add((int)frame.IP);
            if (instructionPointers.Count < instructionStepCount)
            {
                session.StepInstruction();
            }
            else
            {
                session.Continue();
            }
        };

        session.StepInstruction();
        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        instructionPointers.Count.ShouldBe(instructionStepCount);
        for (var index = 1; index < instructionPointers.Count; index++)
        {
            instructionPointers[index].ShouldBeGreaterThan(instructionPointers[index - 1]);
        }
    }

    [Test]
    public async Task Debugger_StepInto_DescendsIntoFunctionCall()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var source = """

                     fn compute(val1, val2) {
                         val res = val1 + val2;
                         ret res;
                     }

                     val r = compute(5, 10);

                     """;

        var chunk = compiler.Compile(source, "test_step_into.vil");

        var stoppedFunctions = new List<string>();

        session.AddBreakpoint(new SourceLocation("test_step_into.vil", 7, 0));
        session.OnStopped += (_, frame, _) =>
        {
            stoppedFunctions.Add(frame.Chunk.Name ?? "<unknown>");

            if (stoppedFunctions.Count == 1)
            {
                session.StepInto();
            }
            else
            {
                session.Continue();
            }
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        stoppedFunctions.Count.ShouldBe(2);
        stoppedFunctions[0].ShouldBe("!_root_chunk!test_step_into.vil");
        stoppedFunctions[1].ShouldBe("compute");
    }

    [Test]
    public async Task Debugger_StepOut_ReturnsToCallerFrame()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var source = """

                     fn helper() {
                         val a = 1;
                         val b = 2;
                         ret a + b;
                     }

                     val ans = helper();
                     val after = ans * 2;

                     """;

        var chunk = compiler.Compile(source, "test_step_out.vil");

        var stoppedDepths = new List<int>();

        session.AddBreakpoint(new SourceLocation("test_step_out.vil", 3, 0));
        session.OnStopped += (fiber, _, _) =>
        {
            stoppedDepths.Add(fiber.CallStack.Count);

            if (stoppedDepths.Count == 1)
            {
                session.StepOut();
            }
            else
            {
                session.Continue();
            }
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        stoppedDepths.Count.ShouldBe(2);
        stoppedDepths[0].ShouldBe(2); // inside helper
        stoppedDepths[1].ShouldBe(1); // returned to root
    }

}
