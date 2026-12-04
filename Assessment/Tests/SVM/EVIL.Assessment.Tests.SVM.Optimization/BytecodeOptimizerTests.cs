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