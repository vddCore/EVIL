namespace EVIL.Assessment.Tests.SVM.Optimization;

using System.Collections.Generic;
using System.IO;
using System.Linq;
using EVIL.Assessment.Tests.Base;
using EVIL.Core.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;
using EVIL.SVM.TranslationEngine;
using EVIL.SVM.TranslationEngine.Optimization;
using EVIL.SVM.TranslationEngine.Optimization.Optimizers;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;

[TestFixture]
public class BytecodeOptimizerTests : EvilTest
{
    [Test]
    public void Compiler_RegistersOptimizersInOrder_ForEveryChunk()
    {
        var calls = new List<string>();
        var compiler = new Compiler(new CompilerOptions
        {
            BytecodeOptimizers =
            [
                new RecordingOptimizer("first", calls),
                new RecordingOptimizer("second", calls)
            ]
        });

        var chunk = compiler.Compile("fn test() { val child = fn() -> 1; ret child(); }");
        var chunks = GetChunkTree(chunk).ToArray();
        var expected = chunks.SelectMany(currentChunk => new[]
        {
            $"first:{currentChunk.Name}",
            $"second:{currentChunk.Name}"
        });

        Assert.That(calls, Is.EqualTo(expected));
    }

    [Test]
    public void ControlFlowGraph_WithChunk_ExposesSuccessorsAndPredecessors()
    {
        using var chunk = new Chunk("control_flow_test");
        var endLabel = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.NOOP);
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(endLabel);
        chunk.CodeGenerator.Emit(OpCode.LDZERO);
        chunk.UpdateLabel(endLabel, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);
        var optimizer = new CapturingControlFlowOptimizer();

        new BytecodeOptimizerPipeline([optimizer]).Optimize(chunk);

        Assert.That(optimizer.ControlFlow, Is.Not.Null);
        Assert.That(optimizer.ControlFlow!.Successors[0], Is.EqualTo(new[] { 1 }));
        Assert.That(optimizer.ControlFlow.Successors[1], Is.EqualTo(new[] { 3 }));
        Assert.That(optimizer.ControlFlow.Successors[2], Is.EqualTo(new[] { 3 }));
        Assert.That(optimizer.ControlFlow.Successors[3], Is.Empty);
        Assert.That(optimizer.ControlFlow.Predecessors[3], Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public void Rewrite_WithBranchesAndDebugOffsets_RemapTargetsAndLocations()
    {
        using var chunk = new Chunk("rewrite_test");
        var label = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.NOOP);
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(label);
        chunk.CodeGenerator.Emit(OpCode.LDNIL);
        chunk.UpdateLabel(label, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);
        var stringId = (int)chunk.StringPool.FetchOrAdd("constant_pool_value");
        chunk.DebugDatabase.DefinedAt = new SourceLocation("rewrite_test.vil", 1, 1, 1, 10, 0, 9);
        var statementLocation = new SourceLocation("rewrite_test.vil", 12, 3, 12, 9, 55, 6);
        chunk.DebugDatabase.AddDebugRecord(
            new SourceLocation("rewrite_test.vil", 10, 1, 10, 2, 40, 1),
            0
        );
        chunk.DebugDatabase.AddDebugRecord(
            new SourceLocation("rewrite_test.vil", 11, 1, 11, 2, 45, 1),
            1
        );
        chunk.DebugDatabase.AddStatementRecord(7, statementLocation);

        new BytecodeOptimizerPipeline([new RemoveLeadingNoopOptimizer()]).Optimize(chunk);

        var instructions = InstructionDecoder.Decode(chunk).Instructions;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(instructions.Select(instruction => instruction.OpCode), Is.EqualTo(
                new[] { OpCode.JUMP, OpCode.LDNIL, OpCode.RET }
            ));
            Assert.That(instructions[0].TargetOffset, Is.EqualTo(6));
            Assert.That(chunk.Labels[label], Is.EqualTo(6));
            Assert.That(
                chunk.DebugDatabase.GetLocationForIP(0),
                Is.EqualTo(new SourceLocation("rewrite_test.vil", 11, 1, 11, 2, 45, 1))
            );
            Assert.That(chunk.DebugDatabase.GetFirstIPForLine(10), Is.EqualTo(-1));
            Assert.That(chunk.DebugDatabase.TryGetStatementAtIP(6, out var statement), Is.True);
            Assert.That(statement.IP, Is.EqualTo(6));
            Assert.That(statement.Location, Is.EqualTo(statementLocation));
        }

        using var serialized = new MemoryStream();
        chunk.Serialize(serialized);
        serialized.Position = 0;
        using var deserialized = Chunk.Deserialize(serialized, out _, out _);
        var deserializedInstructions = InstructionDecoder.Decode(deserialized).Instructions;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(deserialized.Code, Is.EqualTo(chunk.Code));
            Assert.That(deserializedInstructions[0].TargetOffset, Is.EqualTo(6));
            Assert.That(deserialized.StringPool[stringId], Is.EqualTo("constant_pool_value"));
            Assert.That(deserialized.DebugDatabase.TryGetStatementAtIP(6, out var deserializedStatement), Is.True);
            Assert.That(
                deserializedStatement.Location,
                Is.EqualTo(new SourceLocation("rewrite_test.vil", 12, 3, 12, 9))
            );
        }
    }

    [Test]
    public void ConstantFolding_ReducesArithmeticInstructions_UsingCompactConstantEncoding()
    {
        using var chunk = new Chunk("fold_test");
        chunk.CodeGenerator.EmitNumber(6);
        chunk.CodeGenerator.EmitNumber(7);
        chunk.CodeGenerator.Emit(OpCode.ADD);
        chunk.CodeGenerator.Emit(OpCode.RET);
        var originalInstructionCount = InstructionDecoder.Decode(chunk).Instructions.Count;

        new BytecodeOptimizerPipeline([new ConstantFoldingOptimizer()]).Optimize(chunk);

        var instructions = InstructionDecoder.Decode(chunk).Instructions;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(instructions.Count, Is.LessThan(originalInstructionCount));
            Assert.That(instructions.Select(instruction => instruction.OpCode), Is.EqualTo(
                new[] { OpCode.LDNUM_I8, OpCode.RET }
            ));
            Assert.That(chunk.Code[1], Is.EqualTo(13));
        }
    }

    [Test]
    public void Fold_WithThrowingConstantOperations_LeavesThemForRuntime()
    {
        using var chunk = new Chunk("fold_exception_test");
        chunk.CodeGenerator.EmitNumber(1);
        chunk.CodeGenerator.EmitNumber(0);
        chunk.CodeGenerator.Emit(OpCode.DIV);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new ConstantFoldingOptimizer()])
            .Optimize(chunk);

        Assert.That(
            InstructionDecoder.Decode(chunk).Instructions.Select(instruction => instruction.OpCode),
            Does.Contain(OpCode.DIV)
        );
    }

    [Test]
    public void Optimize_WithFoldableChunk_PreservesRuntimeValue()
    {
        using var chunk = new Chunk("runtime_fold_test");
        chunk.CodeGenerator.EmitNumber(6);
        chunk.CodeGenerator.EmitNumber(7);
        chunk.CodeGenerator.Emit(OpCode.ADD);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new ConstantFoldingOptimizer()]).Optimize(chunk);
        VM.MainFiber.Schedule(chunk);
        VM.MainFiber.BlockUntilFinished();

        Assert.That(VM.MainFiber.PopValue().Number, Is.EqualTo(13));
    }

    [Test]
    public void Fold_WithStringConstants_UpdatesExistingStringPool()
    {
        using var chunk = new Chunk("string_fold_test");
        var firstString = (int)chunk.StringPool.FetchOrAdd("hello");
        var secondString = (int)chunk.StringPool.FetchOrAdd(" world");
        chunk.CodeGenerator.Emit(OpCode.LDSTR, firstString);
        chunk.CodeGenerator.Emit(OpCode.LDSTR, secondString);
        chunk.CodeGenerator.Emit(OpCode.ADD);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new ConstantFoldingOptimizer()]).Optimize(chunk);

        var instructions = InstructionDecoder.Decode(chunk).Instructions;
        Assert.That(instructions.Select(instruction => instruction.OpCode), Is.EqualTo(
            new[] { OpCode.LDSTR, OpCode.RET }
        ));
        var foldedStringId = (int)instructions[0].Operands[0].RawValue;
        Assert.That(chunk.StringPool[foldedStringId], Is.EqualTo("hello world"));
    }

    [Test]
    public void Optimize_WithKnownConstantBranches_RemovesDeadPaths()
    {
        using var chunk = new Chunk("branch_test");
        var endLabel = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.LDTRUE);
        chunk.CodeGenerator.Emit(OpCode.FJMP);
        chunk.CodeGenerator.EmitJumpTarget(endLabel);
        chunk.CodeGenerator.Emit(OpCode.LDZERO);
        chunk.CodeGenerator.Emit(OpCode.RET);
        chunk.UpdateLabel(endLabel, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.LDNIL);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline(
        [
            new ConstantBranchOptimizer(),
            new ReachabilityOptimizer()
        ]).Optimize(chunk);

        Assert.That(
            InstructionDecoder.Decode(chunk)
                              .Instructions
                              .Select(instruction => instruction.OpCode),
            Is.EqualTo(new[] { OpCode.LDZERO, OpCode.RET })
        );
    }

    [Test]
    public void Optimize_WithRedundantJumpAndPushPop_RemovesInstructions()
    {
        using var chunk = new Chunk("peephole_test");
        var nextLabel = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(nextLabel);
        chunk.UpdateLabel(nextLabel, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.NOOP);
        chunk.CodeGenerator.Emit(OpCode.LDONE);
        chunk.CodeGenerator.Emit(OpCode.POP);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new PeepholeOptimizer()]).Optimize(chunk);

        Assert.That(
            InstructionDecoder.Decode(chunk).Instructions.Select(instruction => instruction.OpCode),
            Is.EqualTo(new[] { OpCode.NOOP, OpCode.RET })
        );
    }

    [TestCase(OpCode.JUMP)]
    [TestCase(OpCode.FJMP)]
    [TestCase(OpCode.TJMP)]
    [TestCase(OpCode.NJMP)]
    [TestCase(OpCode.VJMP)]
    public void Optimize_WithForwardJumpTrampolines_RetargetsBranch(OpCode branchOpCode)
    {
        using var chunk = new Chunk("branch_threading_test");
        var firstTrampoline = chunk.CreateLabel();
        var secondTrampoline = chunk.CreateLabel();
        var finalTarget = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(branchOpCode);
        chunk.CodeGenerator.EmitJumpTarget(firstTrampoline);
        chunk.CodeGenerator.Emit(OpCode.RET);
        chunk.UpdateLabel(firstTrampoline, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(secondTrampoline);
        chunk.UpdateLabel(secondTrampoline, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(finalTarget);
        chunk.UpdateLabel(finalTarget, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new BranchThreadingOptimizer()]).Optimize(chunk);

        var instructions = InstructionDecoder.Decode(chunk).Instructions;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(instructions[0].OpCode, Is.EqualTo(branchOpCode));
            Assert.That(instructions[0].TargetOffset, Is.EqualTo(instructions[^1].Offset));
            Assert.That(instructions[2].OpCode, Is.EqualTo(OpCode.JUMP));
            Assert.That(instructions[2].TargetOffset, Is.EqualTo(instructions[^1].Offset));
            Assert.That(instructions[3].OpCode, Is.EqualTo(OpCode.JUMP));
            Assert.That(instructions[3].TargetOffset, Is.EqualTo(instructions[^1].Offset));
        }
    }

    [Test]
    public void Optimize_WithLoopBackEdgeThroughTrampoline_RetargetsBackward()
    {
        using var chunk = new Chunk("branch_threading_loop_test");
        var loopStart = chunk.CreateLabel();
        var trampoline = chunk.CreateLabel();
        chunk.UpdateLabel(loopStart, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.NOOP);
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(trampoline);
        chunk.CodeGenerator.Emit(OpCode.RET);
        chunk.UpdateLabel(trampoline, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(loopStart);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new BranchThreadingOptimizer()]).Optimize(chunk);

        var instructions = InstructionDecoder.Decode(chunk).Instructions;
        Assert.That(instructions[1].TargetOffset, Is.EqualTo(instructions[0].Offset));
    }

    [Test]
    public void Optimize_WithJumpTrampolineCycle_LeavesBranchesUnchanged()
    {
        using var chunk = new Chunk("branch_threading_cycle_test");
        var firstTrampoline = chunk.CreateLabel();
        var secondTrampoline = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.FJMP);
        chunk.CodeGenerator.EmitJumpTarget(firstTrampoline);
        chunk.CodeGenerator.Emit(OpCode.RET);
        chunk.UpdateLabel(firstTrampoline, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(secondTrampoline);
        chunk.UpdateLabel(secondTrampoline, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(firstTrampoline);

        var originalTargets = InstructionDecoder.Decode(chunk).Instructions
            .Where(instruction => instruction.IsBranch)
            .Select(instruction => instruction.TargetOffset)
            .ToArray();

        new BytecodeOptimizerPipeline([new BranchThreadingOptimizer()]).Optimize(chunk);

        Assert.That(
            InstructionDecoder.Decode(chunk).Instructions
                .Where(instruction => instruction.IsBranch)
                .Select(instruction => instruction.TargetOffset),
            Is.EqualTo(originalTargets)
        );
    }

    [Test]
    public void Optimize_WithJumpChainCrossingProtectedRegionBoundary_LeavesBranchesUnchanged()
    {
        using var chunk = new Chunk("branch_threading_protected_test");
        var trampoline = chunk.CreateLabel();
        var destination = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.FJMP);
        chunk.CodeGenerator.EmitJumpTarget(trampoline);
        chunk.CodeGenerator.Emit(OpCode.RET);
        chunk.UpdateLabel(trampoline, chunk.CodeGenerator.IP);
        var bodyStart = chunk.CodeGenerator.IP;
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(destination);
        var bodyEnd = chunk.CodeGenerator.IP;
        chunk.UpdateLabel(destination, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);
        var region = chunk.AllocateProtectedRegion();
        region.BodyStartAddress = bodyStart;
        region.BodyEndAddress = bodyEnd;
        region.HandlerAddress = bodyEnd;

        new BytecodeOptimizerPipeline([new BranchThreadingOptimizer()]).Optimize(chunk);

        var instructions = InstructionDecoder.Decode(chunk).Instructions;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(instructions[0].TargetOffset, Is.EqualTo(bodyStart));
            Assert.That(instructions[2].TargetOffset, Is.EqualTo(bodyEnd));
        }
    }

    [TestCase(OpCode.FJMP, OpCode.TJMP)]
    [TestCase(OpCode.TJMP, OpCode.FJMP)]
    public void Optimize_WithConditionalJumpOverTargetBlock_FoldsAndPreservesMappings(
        OpCode originalBranch,
        OpCode inverseBranch)
    {
        using var chunk = new Chunk("conditional_jump_folding_test");
        var afterJump = chunk.CreateLabel();
        var destination = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.LDTRUE);
        var branchOffset = chunk.CodeGenerator.IP;
        chunk.CodeGenerator.Emit(originalBranch);
        chunk.CodeGenerator.EmitJumpTarget(afterJump);
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(destination);
        chunk.UpdateLabel(afterJump, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);
        chunk.UpdateLabel(destination, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);
        var branchLocation = new SourceLocation("conditional_jump_folding_test.vil", 4, 1, 4, 5, branchOffset, 4);
        chunk.DebugDatabase.AddDebugRecord(branchLocation, branchOffset);
        var originalInstructionCount = InstructionDecoder.Decode(chunk).Instructions.Count;

        new BytecodeOptimizerPipeline([new ConditionalJumpFoldingOptimizer()]).Optimize(chunk);

        var instructions = InstructionDecoder.Decode(chunk).Instructions;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(instructions.Select(instruction => instruction.OpCode), Is.EqualTo(
                new[] { OpCode.LDTRUE, inverseBranch, OpCode.RET, OpCode.RET }
            ));
            Assert.That(instructions[1].TargetOffset, Is.EqualTo(chunk.Labels[destination]));
            Assert.That(chunk.Labels[afterJump], Is.EqualTo(instructions[2].Offset));
            Assert.That(chunk.DebugDatabase.GetLocationForIP(instructions[1].Offset), Is.EqualTo(branchLocation));
            Assert.That(instructions.Count, Is.EqualTo(originalInstructionCount - 1));
        }
    }

    [Test]
    public void Optimize_WithIndependentlyTargetedFollowingJump_LeavesPairUnchanged()
    {
        using var chunk = new Chunk("conditional_jump_entry_test");
        var jumpEntry = chunk.CreateLabel();
        var afterJump = chunk.CreateLabel();
        var destination = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(jumpEntry);
        chunk.CodeGenerator.Emit(OpCode.LDTRUE);
        chunk.CodeGenerator.Emit(OpCode.FJMP);
        chunk.CodeGenerator.EmitJumpTarget(afterJump);
        chunk.UpdateLabel(jumpEntry, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(destination);
        chunk.UpdateLabel(afterJump, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);
        chunk.UpdateLabel(destination, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new ConditionalJumpFoldingOptimizer()]).Optimize(chunk);

        var instructions = InstructionDecoder.Decode(chunk).Instructions;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(instructions[2].OpCode, Is.EqualTo(OpCode.FJMP));
            Assert.That(instructions[3].OpCode, Is.EqualTo(OpCode.JUMP));
            Assert.That(instructions[3].IsJumpTarget, Is.True);
        }
    }

    [Test]
    public void Optimize_WithProtectedBoundaryIntersectingFold_LeavesPairUnchanged()
    {
        using var chunk = new Chunk("conditional_jump_protected_test");
        var afterJump = chunk.CreateLabel();
        var destination = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.LDTRUE);
        chunk.CodeGenerator.Emit(OpCode.FJMP);
        chunk.CodeGenerator.EmitJumpTarget(afterJump);
        var jumpOffset = chunk.CodeGenerator.IP;
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(destination);
        var afterJumpOffset = chunk.CodeGenerator.IP;
        chunk.UpdateLabel(afterJump, afterJumpOffset);
        chunk.CodeGenerator.Emit(OpCode.RET);
        chunk.UpdateLabel(destination, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);
        var region = chunk.AllocateProtectedRegion();
        region.BodyStartAddress = jumpOffset;
        region.BodyEndAddress = afterJumpOffset;
        region.HandlerAddress = chunk.CodeGenerator.IP;

        new BytecodeOptimizerPipeline([new ConditionalJumpFoldingOptimizer()]).Optimize(chunk);

        var instructions = InstructionDecoder.Decode(chunk).Instructions;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(instructions[1].OpCode, Is.EqualTo(OpCode.FJMP));
            Assert.That(instructions[2].OpCode, Is.EqualTo(OpCode.JUMP));
        }
    }

    [Test]
    public void Run_WithOptimizedLoopBranches_ProducesSameResultsAsUnoptimizedLoops()
    {
        const string whileSource = """
            fn test() {
              rw val i = 0, total = 0;
              while (i < 6) {
                i++;
                if (i == 2) { skip; }
                if (i == 5) { break; }
                if (i == 3) {} else { total += i; }
                if (i == 3) { total += 1; }
              }
              ret total;
            }
            """;
        const string forSource = """
            fn test() {
              rw val total = 0;
              for (rw val i = 0; i < 6; i++) {
                if (i == 2) { skip; }
                if (i == 5) { break; }
                if (i == 3) {} else { total += i; }
                if (i == 3) { total += 1; }
              }
              ret total;
            }
            """;
        const string doWhileSource = """
            fn test() {
              rw val i = 0, total = 0;
              do {
                i++;
                if (i == 2) { skip; }
                if (i == 5) { break; }
                if (i == 3) {} else { total += i; }
                if (i == 3) { total += 1; }
              } while (i < 6);
              ret total;
            }
            """;
        const string eachSource = """
            fn test() {
              val values = { 1, 2, 3, 4, 5 };
              rw val total = 0;
              each (rw val value : values) {
                if (value == 2) { skip; }
                if (value == 5) { break; }
                if (value == 3) {} else { total += value; }
                if (value == 3) { total += 1; }
              }
              ret total;
            }
            """;

        AssertLoopOptimizationPreservesResult(whileSource, 6);
        AssertLoopOptimizationPreservesResult(forSource, 6);
        AssertLoopOptimizationPreservesResult(doWhileSource, 6);
        AssertLoopOptimizationPreservesResult(eachSource, 6);
    }

    [Test]
    public void Optimize_WithRedundantDuplicateAndPop_RemovesBothInstructions()
    {
        using var chunk = new Chunk("redundant_stack_test");
        chunk.CodeGenerator.Emit(OpCode.DUP);
        chunk.CodeGenerator.Emit(OpCode.POP);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new RedundantStackOptimizer()]).Optimize(chunk);

        Assert.That(
            InstructionDecoder.Decode(chunk).Instructions.Select(instruction => instruction.OpCode),
            Is.EqualTo(new[] { OpCode.RET })
        );
    }

    [Test]
    public void Optimize_WithIndependentlyTargetedDuplicateOrPop_LeavesPairUnchanged()
    {
        using var duplicateTargetChunk = new Chunk("duplicate_target_test");
        var duplicateTarget = duplicateTargetChunk.CreateLabel();
        duplicateTargetChunk.CodeGenerator.Emit(OpCode.JUMP);
        duplicateTargetChunk.CodeGenerator.EmitJumpTarget(duplicateTarget);
        duplicateTargetChunk.UpdateLabel(duplicateTarget, duplicateTargetChunk.CodeGenerator.IP);
        duplicateTargetChunk.CodeGenerator.Emit(OpCode.DUP);
        duplicateTargetChunk.CodeGenerator.Emit(OpCode.POP);
        duplicateTargetChunk.CodeGenerator.Emit(OpCode.RET);

        using var popTargetChunk = new Chunk("pop_target_test");
        var popTarget = popTargetChunk.CreateLabel();
        popTargetChunk.CodeGenerator.Emit(OpCode.JUMP);
        popTargetChunk.CodeGenerator.EmitJumpTarget(popTarget);
        popTargetChunk.CodeGenerator.Emit(OpCode.DUP);
        popTargetChunk.UpdateLabel(popTarget, popTargetChunk.CodeGenerator.IP);
        popTargetChunk.CodeGenerator.Emit(OpCode.POP);
        popTargetChunk.CodeGenerator.Emit(OpCode.RET);

        var pipeline = new BytecodeOptimizerPipeline([new RedundantStackOptimizer()]);
        pipeline.Optimize(duplicateTargetChunk);
        pipeline.Optimize(popTargetChunk);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                InstructionDecoder.Decode(duplicateTargetChunk).Instructions.Select(instruction => instruction.OpCode),
                Does.Contain(OpCode.DUP).And.Contain(OpCode.POP)
            );
            Assert.That(
                InstructionDecoder.Decode(popTargetChunk).Instructions.Select(instruction => instruction.OpCode),
                Does.Contain(OpCode.DUP).And.Contain(OpCode.POP)
            );
        }
    }

    [Test]
    public void Optimize_WithRepeatedCompactAndGeneralLocalReads_UsesDuplicate()
    {
        using var chunk = new Chunk("repeated_local_read_test");
        chunk.CodeGenerator.EmitGetLocal(2);
        chunk.CodeGenerator.Emit(OpCode.GETLOCAL);
        chunk.CodeGenerator.Emit(2);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new RepeatedLocalReadOptimizer()]).Optimize(chunk);

        Assert.That(
            InstructionDecoder.Decode(chunk).Instructions.Select(instruction => instruction.OpCode),
            Is.EqualTo(new[] { OpCode.GETLOCAL_2, OpCode.DUP, OpCode.RET })
        );
    }

    [Test]
    public void Optimize_WithRepeatedByteAndGeneralLocalReads_UsesDuplicate()
    {
        using var chunk = new Chunk("repeated_byte_local_read_test");
        chunk.CodeGenerator.Emit(OpCode.GETLOCAL_B, (byte)200);
        chunk.CodeGenerator.Emit(OpCode.GETLOCAL);
        chunk.CodeGenerator.Emit(200);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new RepeatedLocalReadOptimizer()]).Optimize(chunk);

        Assert.That(
            InstructionDecoder.Decode(chunk).Instructions.Select(instruction => instruction.OpCode),
            Is.EqualTo(new[] { OpCode.GETLOCAL_B, OpCode.DUP, OpCode.RET })
        );
    }

    [Test]
    public void Optimize_WithRepeatedLocalReadTargetedAtSecondRead_LeavesReadsUnchanged()
    {
        using var chunk = new Chunk("repeated_local_target_test");
        var secondRead = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(secondRead);
        chunk.CodeGenerator.EmitGetLocal(0);
        chunk.UpdateLabel(secondRead, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.EmitGetLocal(0);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new RepeatedLocalReadOptimizer()]).Optimize(chunk);

        Assert.That(
            InstructionDecoder.Decode(chunk).Instructions.Select(instruction => instruction.OpCode),
            Is.EqualTo(new[] { OpCode.JUMP, OpCode.GETLOCAL_0, OpCode.GETLOCAL_0, OpCode.RET })
        );
    }

    [TestCase(OpCode.FJMP, OpCode.TJMP)]
    [TestCase(OpCode.TJMP, OpCode.FJMP)]
    public void Optimize_WithNegatedConditionalBranch_InvertsOpcodeAndPreservesTarget(
        OpCode originalBranch,
        OpCode expectedBranch)
    {
        using var chunk = new Chunk("negated_branch_test");
        var target = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.LDTRUE);
        chunk.CodeGenerator.Emit(OpCode.LNOT);
        var branchOffset = chunk.CodeGenerator.IP;
        chunk.CodeGenerator.Emit(originalBranch);
        chunk.CodeGenerator.EmitJumpTarget(target);
        chunk.CodeGenerator.Emit(OpCode.LDZERO);
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        var end = chunk.CreateLabel();
        chunk.CodeGenerator.EmitJumpTarget(end);
        chunk.UpdateLabel(target, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.LDONE);
        chunk.UpdateLabel(end, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);
        var branchLocation = new SourceLocation("negated_branch_test.vil", 4, 1, 4, 5, branchOffset, 4);
        chunk.DebugDatabase.AddDebugRecord(branchLocation, branchOffset);

        new BytecodeOptimizerPipeline([new NegatedBranchOptimizer()]).Optimize(chunk);

        var instructions = InstructionDecoder.Decode(chunk).Instructions;
        var branch = instructions.Single(instruction => instruction.OpCode == expectedBranch);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(instructions.Select(instruction => instruction.OpCode), Does.Not.Contain(OpCode.LNOT));
            Assert.That(branch.TargetOffset, Is.EqualTo(instructions.Single(instruction => instruction.OpCode == OpCode.LDONE).Offset));
            Assert.That(chunk.DebugDatabase.GetLocationForIP(branch.Offset), Is.EqualTo(branchLocation));
            Assert.That(chunk.Labels[target], Is.EqualTo(branch.TargetOffset));
        }
    }

    [Test]
    public void Optimize_WithNegatedBranchTargetedAtBranch_LeavesSequenceUnchanged()
    {
        using var chunk = new Chunk("negated_branch_target_test");
        var branch = chunk.CreateLabel();
        var target = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(branch);
        chunk.CodeGenerator.Emit(OpCode.LNOT);
        chunk.UpdateLabel(branch, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.FJMP);
        chunk.CodeGenerator.EmitJumpTarget(target);
        chunk.UpdateLabel(target, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);

        new BytecodeOptimizerPipeline([new NegatedBranchOptimizer()]).Optimize(chunk);

        Assert.That(
            InstructionDecoder.Decode(chunk).Instructions.Select(instruction => instruction.OpCode),
            Is.EqualTo(new[] { OpCode.JUMP, OpCode.LNOT, OpCode.FJMP, OpCode.RET })
        );
    }

    [Test]
    public void Optimize_WithNegatedBranchAcrossProtectedRegionBoundary_LeavesSequenceUnchanged()
    {
        using var chunk = new Chunk("negated_branch_protected_boundary_test");
        var target = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.LDTRUE);
        chunk.CodeGenerator.Emit(OpCode.LNOT);
        var branchOffset = chunk.CodeGenerator.IP;
        chunk.CodeGenerator.Emit(OpCode.FJMP);
        chunk.CodeGenerator.EmitJumpTarget(target);
        var bodyEnd = chunk.CodeGenerator.IP;
        chunk.UpdateLabel(target, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);
        var region = chunk.AllocateProtectedRegion();
        region.BodyStartAddress = branchOffset;
        region.BodyEndAddress = bodyEnd;
        region.HandlerAddress = chunk.CodeGenerator.IP;

        new BytecodeOptimizerPipeline([new NegatedBranchOptimizer()]).Optimize(chunk);

        Assert.That(
            InstructionDecoder.Decode(chunk).Instructions.Select(instruction => instruction.OpCode),
            Is.EqualTo(new[] { OpCode.LDTRUE, OpCode.LNOT, OpCode.FJMP, OpCode.RET })
        );
    }

    [Test]
    public void Run_WithNegatedConditional_ProducesSameResultsWithAndWithoutOptimization()
    {
        const string source = "fn test(value) { ret !value ? true : false; }";
        var optimizedCompiler = new Compiler(new CompilerOptions { EnableAnalyzers = false });
        var unoptimizedCompiler = new Compiler(new CompilerOptions
        {
            EnableAnalyzers = false,
            OptimizeCodeGeneration = false
        });
        var optimizedChunk = optimizedCompiler.Compile(source);
        var unoptimizedChunk = unoptimizedCompiler.Compile(source);
        var optimizedInstructions = InstructionDecoder.Decode(optimizedChunk["test"]!).Instructions;
        var unoptimizedInstructions = InstructionDecoder.Decode(unoptimizedChunk["test"]!).Instructions;

        var optimizedTrueResult = RunFunction(optimizedChunk, DynamicValue.True).Boolean;
        var optimizedFalseResult = RunFunction(optimizedChunk, DynamicValue.False).Boolean;
        var unoptimizedTrueResult = RunFunction(unoptimizedChunk, DynamicValue.True).Boolean;
        var unoptimizedFalseResult = RunFunction(unoptimizedChunk, DynamicValue.False).Boolean;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(optimizedTrueResult, Is.EqualTo(unoptimizedTrueResult));
            Assert.That(optimizedFalseResult, Is.EqualTo(unoptimizedFalseResult));
            Assert.That(optimizedTrueResult, Is.False);
            Assert.That(optimizedFalseResult, Is.True);
            Assert.That(optimizedInstructions.Count, Is.LessThan(unoptimizedInstructions.Count));
            Assert.That(optimizedInstructions.Select(instruction => instruction.OpCode), Does.Contain(OpCode.TJMP));
            Assert.That(unoptimizedInstructions.Select(instruction => instruction.OpCode), Does.Contain(OpCode.LNOT));
        }
    }

    [Test]
    public void Optimize_WithChainedSafeNavigation_RetargetsInnerNullBranch()
    {
        const string source = "fn test() { val a = nil; ret a?.b?.c; }";
        var optimizedCompiler = new Compiler(new CompilerOptions { EnableAnalyzers = false });
        var unoptimizedCompiler = new Compiler(new CompilerOptions
        {
            EnableAnalyzers = false,
            OptimizeCodeGeneration = false
        });
        var optimizedInstructions = InstructionDecoder.Decode(optimizedCompiler.Compile(source)["test"]!).Instructions;
        var unoptimizedInstructions = InstructionDecoder.Decode(unoptimizedCompiler.Compile(source)["test"]!).Instructions;
        var optimizedJumps = GetSafeNavigationJumps(optimizedInstructions);
        var unoptimizedJumps = GetSafeNavigationJumps(unoptimizedInstructions);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(optimizedJumps, Has.Length.EqualTo(2));
            Assert.That(unoptimizedJumps, Has.Length.EqualTo(2));
            Assert.That(optimizedJumps[0].TargetOffset, Is.EqualTo(optimizedJumps[1].TargetOffset));
            Assert.That(unoptimizedJumps[0].TargetOffset, Is.Not.EqualTo(unoptimizedJumps[1].TargetOffset));
        }
    }

    [Test]
    public void Run_WithNilBaseAndChainedSafeNavigation_ReturnsNil()
    {
        var result = EvilTestResult("fn test() { val a = nil; ret a?.b?.c; }");

        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Nil));
    }

    [Test]
    public void Run_WithNilBaseAndChainedSafeNavigation_SkipsLaterIndexer()
    {
        var result = EvilTestResult("fn test() { val a = nil; ret a?.b?[1 / 0]; }");

        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Nil));
    }

    private sealed class RecordingOptimizer(string name, List<string> calls) : IBytecodeOptimizer
    {
        public void Optimize(BytecodeOptimizationContext context)
            => calls.Add($"{name}:{context.Chunk.Name}");
    }

    private sealed class RemoveLeadingNoopOptimizer : IBytecodeOptimizer
    {
        public void Optimize(BytecodeOptimizationContext context)
        {
            if (context.Instructions.Count > 0 && context.Instructions[0].OpCode == OpCode.NOOP)
            {
                context.RemoveInstructions(0, 1);
            }
        }
    }

    private sealed class CapturingControlFlowOptimizer : IBytecodeOptimizer
    {
        public BytecodeControlFlowGraph? ControlFlow { get; private set; }

        public void Optimize(BytecodeOptimizationContext context)
            => ControlFlow = context.ControlFlow;
    }

    private static Instruction[] GetSafeNavigationJumps(IReadOnlyList<Instruction> instructions)
        => Enumerable.Range(0, instructions.Count - 2)
            .Where(index => instructions[index].OpCode == OpCode.DUP
                && instructions[index + 1].OpCode == OpCode.VJMP
                && instructions[index + 2].OpCode == OpCode.JUMP)
            .Select(index => instructions[index + 2])
            .ToArray();

    private void AssertLoopOptimizationPreservesResult(string source, double expectedResult)
    {
        var optimizedChunk = new Compiler(new CompilerOptions { EnableAnalyzers = false }).Compile(source);
        var unoptimizedChunk = new Compiler(new CompilerOptions
        {
            EnableAnalyzers = false,
            OptimizeCodeGeneration = false
        }).Compile(source);
        var optimizedInstructions = InstructionDecoder.Decode(optimizedChunk["test"]!).Instructions;
        var unoptimizedInstructions = InstructionDecoder.Decode(unoptimizedChunk["test"]!).Instructions;
        var optimizedResult = RunFunction(optimizedChunk).Number;
        var unoptimizedResult = RunFunction(unoptimizedChunk).Number;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(optimizedResult, Is.EqualTo(unoptimizedResult));
            Assert.That(optimizedResult, Is.EqualTo(expectedResult));
            Assert.That(optimizedInstructions.Count, Is.LessThan(unoptimizedInstructions.Count));
        }
    }

    private DynamicValue RunFunction(Chunk module, params DynamicValue[] arguments)
    {
        VM.MainFiber.Schedule(module);
        VM.MainFiber.Schedule(module["test"]!, false, arguments);
        VM.MainFiber.Resume();
        VM.MainFiber.BlockUntilFinished();
        return VM.MainFiber.PopValue();
    }

    private static IEnumerable<Chunk> GetChunkTree(Chunk chunk)
    {
        yield return chunk;

        foreach (var subChunk in chunk.SubChunks)
        {
            foreach (var nestedChunk in GetChunkTree(subChunk))
            {
                yield return nestedChunk;
            }
        }
    }
}