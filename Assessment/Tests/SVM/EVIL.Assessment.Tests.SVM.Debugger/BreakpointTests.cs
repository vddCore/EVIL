namespace EVIL.Assessment.Tests.SVM.Debugger;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EVIL.Assessment.Tests.SVM.Debugger.Utilities;
using EVIL.Core.Diagnostics;
using EVIL.SVM.Debugger;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;
using EVIL.SVM.Runtime;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Concurrency;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class BreakpointTests
{
    [Test]
    public async Task Pause_OnUnhandledException_StopsAtThrowSiteWithLocals()
    {
        const string source = """
            fn fail() {
                val marker = 42;
                throw error("failure");
            }

            fail();
            """;
        
        var vm = new VirtualMachine(static (_, _) => { });
        var runtime = new EvilRuntime(vm);
        runtime.RegisterBuiltInModules();
        
        var compiler = new Compiler();
        var chunk = compiler.Compile(source, "exception_break.vil");
        
        var session = new DebuggerSession(vm);
        
        var exceptionThrown = new TaskCompletionSource<UserUnhandledExceptionException>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        
        session.OnExceptionThrown += (_, exception) =>
        {
            if (exception is UserUnhandledExceptionException userException)
            {
                exceptionThrown.TrySetResult(userException);
            }
        };

        vm.MainFiber.Schedule(chunk);
        vm.Run();

        try
        {
            var exception = await exceptionThrown.Task.WaitAsync(
                TimeSpan.FromSeconds(10)
            );
            
            session.IsPaused.ShouldBeTrue();
            
            vm.MainFiber
              .State
              .ShouldBe(FiberState.Running);
            
            exception.EvilExceptionObject
                     .ToString()
                     .ShouldContain("failure");

            var frame = session.ActiveFiber!
                               .CallStack
                               .Peek()
                               .As<ScriptStackFrame>();
            
            frame.ShouldNotBeNull();
            
            frame.Chunk
                 .DebugDatabase
                 .GetLocationForIP((int)frame.PreviousOpCodeIP)
                 .Line
                 .ShouldBe(3);
            
            session.GetFrameLocals(frame)["marker"]
                   .Number
                   .ShouldBe(42);
        }
        finally
        {
            session.Continue();
        }

        await vm.MainFiber
                .BlockUntilFinishedAsync()
                .WaitAsync(TimeSpan.FromSeconds(10));
        
        vm.Stop();
    }

    [Test]
    public async Task Debugger_BreakOnLine_PausesExecutionAtTargetLine()
    {
        var source = """

                     val a = 1;
                     val b = 2;
                     val c = 3;
                     val d = a + b + c;

                     """;

        
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);


        var chunk = compiler.Compile(source, "test_break.vil");

        var hitCount = 0;
        var hitLocation = SourceLocation.None;

        session.AddBreakpoint(new SourceLocation("test_break.vil", 4, 0));
        session.OnStopped += (_, frame, _) =>
        {
            hitCount++;
            hitLocation = frame.Chunk.DebugDatabase.GetLocationForIP((int)frame.IP);
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        hitCount.ShouldBe(1);
        hitLocation.Line.ShouldBe(4);
    }

    [Test]
    public void Compiler_MapsClosingBraceToExplicitReturnWithoutReplacingRetLocation()
    {
        const string fileName = "closing_brace_mapping.vil";
        const string source = """
                           fn answer() {
                               ret 42;
                           }
                           """;

        var compiler = new Compiler();
        var rootChunk = compiler.Compile(source, fileName);
        var functionChunk = rootChunk["answer"];
        functionChunk.ShouldNotBeNull();

        var debugDatabase = functionChunk!.DebugDatabase;
        var closingBraceIp = debugDatabase.GetFirstIPForLine(3);
        var retInstruction = InstructionDecoder.Decode(functionChunk)
                                             .Instructions
                                             .Single(instruction =>
                                                 instruction.OpCode == OpCode.RET
                                                 && instruction.Location.Line == 2
                                             );

        closingBraceIp.ShouldBe(retInstruction.Offset);
        debugDatabase.GetFirstIPForLine(2).ShouldBeGreaterThanOrEqualTo(0);
        debugDatabase.GetLocationForIP(retInstruction.Offset)
                     .Line
                     .ShouldBe(2);

        using var serialized = new MemoryStream();
        rootChunk.Serialize(serialized);
        serialized.Position = 0;
        using var deserializedRoot = Chunk.Deserialize(serialized, out _, out _);

        var deserializedFunctionChunk = deserializedRoot["answer"]!;
        deserializedFunctionChunk.DebugDatabase
                                 .GetFirstIPForLine(3)
                                 .ShouldBe(retInstruction.Offset);
        deserializedFunctionChunk.DebugDatabase
                                 .GetLocationForIP(retInstruction.Offset)
                                 .Line
                                 .ShouldBe(2);
    }

    [Test]
    public async Task Debugger_BreakpointOnClosingBrace_StopsBeforeRetAndResumesNormally()
    {
        const string fileName = "closing_brace_breakpoint.vil";
        const string source = """
                           fn answer() {
                               val marker = 42;
                               ret marker;
                           }
                           result = answer();
                           """;

        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);
        var chunk = compiler.Compile(source, fileName);
        var stopped = new TaskCompletionSource<(
            string FunctionName,
            int FrameCount,
            SourceLocation ReportedLocation,
            SourceLocation InstructionLocation,
            double Marker
        )>(TaskCreationOptions.RunContinuationsAsynchronously);

        session.AddBreakpoint(new SourceLocation(fileName, 4, 0));
        session.OnStopped += (fiber, frame, _) =>
        {
            stopped.TrySetResult((
                frame.Chunk.Name ?? string.Empty,
                fiber.CallStack.Count,
                session.GetLocationForFrame(frame, (int)frame.IP),
                frame.Chunk.DebugDatabase.GetLocationForIP((int)frame.IP),
                session.GetFrameLocals(frame)["marker"].Number
            ));

            session.Continue();
        };

        vm.MainFiber.Schedule(chunk);
        vm.Run();

        try
        {
            var stop = await stopped.Task.WaitAsync(TimeSpan.FromSeconds(10));

            stop.FunctionName.ShouldBe("answer");
            stop.FrameCount.ShouldBeGreaterThan(1);
            stop.ReportedLocation.Line.ShouldBe(4);
            stop.InstructionLocation.Line.ShouldBe(3);
            stop.Marker.ShouldBe(42);

            await vm.MainFiber
                    .BlockUntilFinishedAsync()
                    .WaitAsync(TimeSpan.FromSeconds(10));

            vm.MainFiber.State.ShouldBe(FiberState.Finished);
            vm.Global["result"].Number.ShouldBe(42);
        }
        finally
        {
            session.Continue();
            vm.Stop();
        }
    }

    [Test]
    public async Task Debugger_BreakpointInAnonymousClosureBody_BindsToClosureInstruction()
    {
        const string fileName = "closure_break.vil";
        const int breakpointLine = 3;
        
        var source = """
                     fn main() {
                         val callback = fn() {
                             val closureMarker = 42;
                             io.println(closureMarker);
                         };
                         callback();
                     }
                     main();
                     """;
        
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);
        
        var chunk = compiler.Compile(source, fileName);
        Chunk? stoppedChunk = null;
        var stoppedLocation = SourceLocation.None;
        var stoppedIp = -1;

        var breakpointId = session.AddBreakpoint(
            new SourceLocation(fileName, breakpointLine, 0)
        );
        
        session.OnStopped += (_, frame, _) =>
        {
            stoppedChunk = frame.Chunk;
            
            stoppedLocation = frame.Chunk.DebugDatabase.GetLocationForIP(
                (int)frame.IP
            );
            
            stoppedIp = (int)frame.IP;
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        var breakpoint = session.GetBreakpoints()
                                .Single(bp => bp.Id == breakpointId);
        
        breakpoint.IsVerified
                  .ShouldBeTrue();
        
        breakpoint.BoundChunk
                  .ShouldBe(stoppedChunk);
        
        breakpoint.BoundIP
                  .ShouldBe(stoppedIp);
        
        stoppedChunk.ShouldNotBe(chunk);
        stoppedLocation.Line.ShouldBe(breakpointLine);
    }

    [Test]
    public async Task Debugger_BreakpointInInvokedClosureInitializer_BindsBeforeReturn()
    {
        const string fileName = "invoked_closure_break.vil";
        const int breakpointLine = 5;
        
        var source = """
                     fn test(a, b) {
                         val x = nil;

                         val z = fn(c, v) {
                             ret x + a * b;
                         }();
                     }

                     test(1, 2);
                     """;
        
        var vm = new VirtualMachine(static (_, _) => { });
        
        var runtime = new EvilRuntime(vm);
        runtime.RegisterBuiltInModules();
        
        var compiler = new Compiler();
        var session = new DebuggerSession(vm);
        
        var chunk = compiler.Compile(source, fileName);
        Chunk? stoppedChunk = null;
        
        var stoppedLocation = SourceLocation.None;
        var stoppedIp = -1;
        var breakpointStopCount = 0;
        var breakpointId = session.AddBreakpoint(new SourceLocation(fileName, breakpointLine, 0));
        var breakpoint = session.GetBreakpoints().Single(bp => bp.Id == breakpointId);
        
        session.OnExceptionThrown += (_, _) => session.Continue();
        session.OnStopped += (_, frame, reason) =>
        {
            if (reason == StopReason.Breakpoint)
            {
                stoppedChunk = frame.Chunk;
                
                stoppedLocation = frame.Chunk.DebugDatabase.GetLocationForIP(
                    (int)frame.IP
                );
                
                stoppedIp = (int)frame.IP;
                breakpointStopCount++;
            }

            session.Detach();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        breakpoint.IsVerified
                  .ShouldBeTrue();
        
        breakpointStopCount.ShouldBe(1);
        
        breakpoint.BoundChunk
                  .ShouldNotBeNull();
        
        stoppedChunk.ShouldNotBeNull();
        
        ReferenceEquals(
            stoppedChunk,
            breakpoint.BoundChunk
        ).ShouldBeFalse();
        
        breakpoint.BoundIP
                  .ShouldBe(stoppedIp);
        
        stoppedChunk.ShouldNotBe(chunk);
        stoppedLocation.Line.ShouldBe(breakpointLine);
    }

    [Test]
    public async Task Debugger_BreakpointOnInvokedClosureCallSite_BindsToInvocationInstruction()
    {
        const string fileName = "invoked_closure_callsite_break.vil";
        const int breakpointLine = 6;
        
        var source = """
                     fn test(a, b) {
                         val x = nil;

                         val z = fn(c, v) {
                             ret x + a * b;
                         }();
                     }

                     test(1, 2);
                     """;
        
        var vm = new VirtualMachine(static (_, _) => { });
        
        var runtime = new EvilRuntime(vm);
        runtime.RegisterBuiltInModules();
        
        var compiler = new Compiler();
        var session = new DebuggerSession(vm);

        var chunk = compiler.Compile(source, fileName);
        var stoppedLocation = SourceLocation.None;
        var breakpointStopCount = 0;
        var breakpointId = session.AddBreakpoint(new SourceLocation(fileName, breakpointLine, 0));
        var breakpoint = session.GetBreakpoints()
                                .Single(bp => bp.Id == breakpointId);
        
        session.OnExceptionThrown += (_, _) => session.Continue();
        session.OnStopped += (_, frame, reason) =>
        {
            if (reason == StopReason.Breakpoint)
            {
                stoppedLocation = frame.Chunk.DebugDatabase.GetLocationForIP(
                    (int)frame.IP
                );
                
                breakpointStopCount++;
                session.Continue();
            }
            else
            {
                session.Detach();
            }
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        breakpoint.IsVerified.ShouldBeTrue();
        breakpointStopCount.ShouldBe(1);
        stoppedLocation.Line.ShouldBe(breakpointLine);
    }

    [Test]
    public async Task Debugger_BreakpointOnSharedClosureLine_BindsEveryMatchingClosure()
    {
        const string fileName = "shared_closure_break.vil";
        const int breakpointLine = 3;
        
        var source = """
                     fn main() {
                         val first = fn() { val firstMarker = 1; }; 
                         val second = fn() { val secondMarker = 2; }; 
                         
                         second();
                     }
                     main();
                     """;
        
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var chunk = compiler.Compile(source, fileName);
        var stoppedLocation = SourceLocation.None;
        var stoppedChunks = new List<Chunk>();

        session.AddBreakpoint(new SourceLocation(fileName, breakpointLine, 0));
        session.OnStopped += (_, frame, _) =>
        {
            stoppedChunks.Add(frame.Chunk);
            
            stoppedLocation = frame.Chunk.DebugDatabase.GetLocationForIP(
                (int)frame.IP
            );
            
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        stoppedLocation.Line.ShouldBe(breakpointLine);
        stoppedChunks.ShouldContain(chunk["main"]!.SubChunks[1]);
    }

    [Test]
    public async Task Debugger_ConditionalBreakpoint_BreaksOnlyWhenConditionIsTrue()
    {
        var source = """

                     for (rw val i = 0; i < 10; i++) {
                         val square = i * i;
                     }

                     """;
        
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var chunk = compiler.Compile(source, "test_cond.vil");
        var hitValues = new List<double>();

        session.AddBreakpoint(
            new SourceLocation("test_cond.vil", 3, 0),
            condition: "i == 7"
        );
        session.OnStopped += (_, frame, _) =>
        {
            var iVal = session.EvaluateInFrame(frame, "i");
            hitValues.Add(iVal.Number);
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        hitValues.Count.ShouldBe(1);
        hitValues[0].ShouldBe(7);
    }

    [Test]
    public async Task HitCondition_WithModuloExpression_BreaksOnEveryNthHit()
    {
        var source = """

                     for (rw val i = 0; i < 9; i++) {
                         val temp = i;
                     }

                     """;
        
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var chunk = compiler.Compile(source, "test_hit_cond.vil");
        var hits = 0;

        session.AddBreakpoint(
            new SourceLocation("test_hit_cond.vil", 3, 0),
            hitCondition: "% 3"
        );
        session.OnStopped += (_, _, _) =>
        {
            hits++;
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        hits.ShouldBe(3); // 3rd, 6th, 9th iteration
    }

    [Test]
    public async Task Debugger_AddressBreakpoint_PausesAtExactIP()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var source = """

                     val a = 10;
                     val b = 20;
                     val c = a + b;

                     """;

        var chunk = compiler.Compile(source, "test_addr_break.vil");
        var disasm = chunk.Disassemble();
        disasm.Instructions.Count.ShouldBeGreaterThan(1);
        var targetInstr = disasm.Instructions[1];

        var hitCount = 0;
        int hitIP = -1;

        session.AddAddressBreakpoint(chunk, targetInstr.Offset);
        session.OnStopped += (_, frame, _) =>
        {
            hitCount++;
            hitIP = (int)frame.IP;
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        hitCount.ShouldBe(1);
        hitIP.ShouldBe(targetInstr.Offset);
    }

    [Test]
    public async Task SetInstructionBreakpoint_WithCondition_EvaluatesCondition()
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var session = new DebuggerSession(vm);

        var source = """

                     rw val x = 0;
                     while (x < 5) {
                         x = x + 1;
                     }

                     """;

        var chunk = compiler.Compile(source, "test_addr_cond.vil");
        var disasm = chunk.Disassemble();

        var loopInstr = disasm.Instructions.FirstOrDefault(
            i => i.Location.Line == 4
        );
        
        loopInstr.ShouldNotBeNull();

        var hitValues = new List<double>();

        session.AddAddressBreakpoint(chunk, loopInstr.Offset, condition: "x == 3");
        session.OnStopped += (_, frame, _) =>
        {
            var val = session.EvaluateInFrame(frame, "x");
            hitValues.Add(val.Number);
            session.Continue();
        };

        vm.Run();
        vm.MainFiber.Schedule(chunk);
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        hitValues.Count.ShouldBe(1);
        hitValues[0].ShouldBe(3);
    }

}
