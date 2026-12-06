namespace EVIL.Assessment.Tests.SVM.Optimization;

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;
using EVIL.SVM.ExecutionEngine.Fusion;
using EVIL.SVM.ExecutionEngine.Fusion.Operations;
using EVIL.SVM.TranslationEngine;
using NUnit.Framework;

[TestFixture]
public class ExecutionPlanTests
{
    [Test]
    public void ExecutionPlan_FusesLessThanAndConditionalBranchAndMapsItsTarget()
    {
        var chunk = new Compiler().Compile(
            "fn work() { rw val i = 0; val limit = 1; while (i < limit) { i++; } ret i; }",
            "less_than_branch_candidate"
        );
        var workChunk = chunk["work"]!;
        var operation = workChunk.ExecutionPlan.Operations
            .OfType<LessThanBranchExecutionOperation>()
            .Single();
        var branchInstruction = operation.SourceInstructions[1];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(operation.SourceInstructionCount, Is.EqualTo(2));
            Assert.That(
                operation.SourceInstructions.Select(instruction => instruction.OpCode),
                Is.EqualTo(new[] { OpCode.CLT, OpCode.FJMP })
            );
            Assert.That(
                operation.SourceInstructionOffsets
                    .Select(workChunk.ExecutionPlan.GetOperationIndex)
                    .Distinct()
                    .Count(),
                Is.EqualTo(1)
            );
            Assert.That(
                branchInstruction.BranchTargets.Single().OperationIndex,
                Is.EqualTo(workChunk.ExecutionPlan.GetOperationIndex(
                    branchInstruction.BranchTargetByteOffsets.Single()
                ))
            );
            Assert.That(
                branchInstruction.BranchTargets.Single().OperationIndex,
                Is.Not.EqualTo(workChunk.ExecutionPlan.GetOperationIndex(operation.ByteOffset))
            );
        }
    }

    [Test]
    public void LessThanBranchFusion_DoesNotCrossInteriorTargetsOrProtectedRegionBoundaries()
    {
        using var branchChunk = new Chunk("less_than_branch_target_boundary_test");
        var interiorTarget = branchChunk.CreateLabel();
        var exitTarget = branchChunk.CreateLabel();
        branchChunk.CodeGenerator.Emit(OpCode.JUMP);
        branchChunk.CodeGenerator.EmitJumpTarget(interiorTarget);
        branchChunk.CodeGenerator.Emit(OpCode.LDZERO);
        branchChunk.CodeGenerator.Emit(OpCode.LDZERO);
        branchChunk.CodeGenerator.Emit(OpCode.CLT);
        branchChunk.UpdateLabel(interiorTarget, branchChunk.CodeGenerator.IP);
        branchChunk.CodeGenerator.Emit(OpCode.FJMP);
        branchChunk.CodeGenerator.EmitJumpTarget(exitTarget);
        branchChunk.UpdateLabel(exitTarget, branchChunk.CodeGenerator.IP);
        branchChunk.CodeGenerator.Emit(OpCode.RET);

        using var protectedChunk = new Chunk("less_than_branch_protected_boundary_test");
        var protectedExit = protectedChunk.CreateLabel();
        protectedChunk.CodeGenerator.Emit(OpCode.LDZERO);
        protectedChunk.CodeGenerator.Emit(OpCode.LDZERO);
        protectedChunk.CodeGenerator.Emit(OpCode.CLT);
        var protectedRegionStart = protectedChunk.CodeGenerator.IP;
        protectedChunk.CodeGenerator.Emit(OpCode.FJMP);
        protectedChunk.CodeGenerator.EmitJumpTarget(protectedExit);
        var protectedRegionEnd = protectedChunk.CodeGenerator.IP;
        protectedChunk.UpdateLabel(protectedExit, protectedChunk.CodeGenerator.IP);
        protectedChunk.CodeGenerator.Emit(OpCode.RET);
        var protectedRegion = protectedChunk.AllocateProtectedRegion();
        protectedRegion.BodyStartAddress = protectedRegionStart;
        protectedRegion.BodyEndAddress = protectedRegionEnd;
        protectedRegion.HandlerAddress = protectedRegionEnd;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                branchChunk.ExecutionPlan.Operations.OfType<LessThanBranchExecutionOperation>(),
                Is.Empty
            );
            Assert.That(
                protectedChunk.ExecutionPlan.Operations.OfType<LessThanBranchExecutionOperation>(),
                Is.Empty
            );
        }
    }

    [Test]
    public void ExecutionPlan_FusesLocalIncrementAndMapsItsSourceInstructions()
    {
        var chunk = new Compiler().Compile(
            "fn work() { rw val value = 0; value++; ret value; }",
            "local_increment_candidate"
        );
        var workChunk = chunk["work"]!;
        var operation = workChunk.ExecutionPlan.Operations
            .OfType<LocalIncrementExecutionOperation>()
            .Single();
        var sourceOpCodes = operation.SourceInstructions
            .Select(instruction => instruction.OpCode)
            .ToArray();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(operation.LocalIndex, Is.EqualTo(0));
            Assert.That(operation.SourceInstructionCount, Is.EqualTo(3));
            Assert.That(
                sourceOpCodes,
                Is.EqualTo(new[]
                {
                    OpCode.GETLOCAL_0,
                    OpCode.INC,
                    OpCode.SETLOCAL_0
                })
            );
            Assert.That(
                operation.SourceInstructionOffsets
                    .Select(workChunk.ExecutionPlan.GetOperationIndex)
                    .Distinct()
                    .Count(),
                Is.EqualTo(1)
            );
        }
    }

    [Test]
    public void LocalIncrementFusion_DoesNotCrossBranchTargetsOrProtectedRegionBoundaries()
    {
        using var branchChunk = new Chunk("local_increment_branch_boundary_test");
        var branchTarget = branchChunk.CreateLabel();
        branchChunk.CodeGenerator.Emit(OpCode.GETLOCAL_0);
        branchChunk.CodeGenerator.Emit(OpCode.JUMP);
        branchChunk.CodeGenerator.EmitJumpTarget(branchTarget);
        branchChunk.UpdateLabel(branchTarget, branchChunk.CodeGenerator.IP);
        branchChunk.CodeGenerator.Emit(OpCode.INC);
        branchChunk.CodeGenerator.Emit(OpCode.SETLOCAL_0);
        branchChunk.CodeGenerator.Emit(OpCode.RET);

        using var mismatchedLocalChunk = new Chunk("local_increment_mismatched_local_test");
        mismatchedLocalChunk.CodeGenerator.Emit(OpCode.GETLOCAL_0);
        mismatchedLocalChunk.CodeGenerator.Emit(OpCode.INC);
        mismatchedLocalChunk.CodeGenerator.Emit(OpCode.SETLOCAL_1);
        mismatchedLocalChunk.CodeGenerator.Emit(OpCode.RET);

        using var protectedChunk = new Chunk("local_increment_protected_boundary_test");
        protectedChunk.CodeGenerator.Emit(OpCode.GETLOCAL_0);
        var protectedRegionStart = protectedChunk.CodeGenerator.IP;
        protectedChunk.CodeGenerator.Emit(OpCode.INC);
        var protectedRegionEnd = protectedChunk.CodeGenerator.IP;
        protectedChunk.CodeGenerator.Emit(OpCode.SETLOCAL_0);
        protectedChunk.CodeGenerator.Emit(OpCode.RET);
        var protectedRegion = protectedChunk.AllocateProtectedRegion();
        protectedRegion.BodyStartAddress = protectedRegionStart;
        protectedRegion.BodyEndAddress = protectedRegionEnd;
        protectedRegion.HandlerAddress = protectedRegionEnd;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                branchChunk.ExecutionPlan.Operations.OfType<LocalIncrementExecutionOperation>(),
                Is.Empty
            );
            Assert.That(
                mismatchedLocalChunk.ExecutionPlan.Operations.OfType<LocalIncrementExecutionOperation>(),
                Is.Empty
            );
            Assert.That(
                protectedChunk.ExecutionPlan.Operations.OfType<LocalIncrementExecutionOperation>(),
                Is.Empty
            );
        }
    }

    [Test]
    public void ExecutionPlan_FusesLocalAddOneAndMapsItsSourceInstructions()
    {
        var chunk = new Compiler().Compile(
            "fn work() { rw val value = 0; value += 1; ret value; }",
            "local_add_one_candidate"
        );
        var workChunk = chunk["work"]!;
        var operation = workChunk.ExecutionPlan.Operations
            .OfType<LocalAddOneExecutionOperation>()
            .Single();
        var sourceOpCodes = operation.SourceInstructions
            .Select(instruction => instruction.OpCode)
            .ToArray();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(operation.LocalIndex, Is.EqualTo(0));
            Assert.That(operation.SourceInstructionCount, Is.EqualTo(4));
            Assert.That(
                sourceOpCodes,
                Is.EqualTo(new[]
                {
                    OpCode.GETLOCAL_0,
                    OpCode.LDONE,
                    OpCode.ADD,
                    OpCode.SETLOCAL_0
                })
            );
            Assert.That(
                operation.SourceInstructionOffsets
                    .Select(workChunk.ExecutionPlan.GetOperationIndex)
                    .Distinct()
                    .Count(),
                Is.EqualTo(1)
            );
        }
    }

    [Test]
    public void LocalAddOneFusion_DoesNotCrossBranchTargetsOrProtectedRegionBoundaries()
    {
        using var branchChunk = new Chunk("local_add_one_branch_boundary_test");
        var branchTarget = branchChunk.CreateLabel();
        branchChunk.CodeGenerator.Emit(OpCode.JUMP);
        branchChunk.CodeGenerator.EmitJumpTarget(branchTarget);
        branchChunk.CodeGenerator.Emit(OpCode.GETLOCAL_0);
        branchChunk.UpdateLabel(branchTarget, branchChunk.CodeGenerator.IP);
        branchChunk.CodeGenerator.Emit(OpCode.LDONE);
        branchChunk.CodeGenerator.Emit(OpCode.ADD);
        branchChunk.CodeGenerator.Emit(OpCode.SETLOCAL_0);
        branchChunk.CodeGenerator.Emit(OpCode.RET);

        using var mismatchedLocalChunk = new Chunk("local_add_one_mismatched_local_test");
        mismatchedLocalChunk.CodeGenerator.Emit(OpCode.GETLOCAL_0);
        mismatchedLocalChunk.CodeGenerator.Emit(OpCode.LDONE);
        mismatchedLocalChunk.CodeGenerator.Emit(OpCode.ADD);
        mismatchedLocalChunk.CodeGenerator.Emit(OpCode.SETLOCAL_1);
        mismatchedLocalChunk.CodeGenerator.Emit(OpCode.RET);

        using var protectedChunk = new Chunk("local_add_one_protected_boundary_test");
        protectedChunk.CodeGenerator.Emit(OpCode.GETLOCAL_0);
        var protectedRegionStart = protectedChunk.CodeGenerator.IP;
        protectedChunk.CodeGenerator.Emit(OpCode.LDONE);
        protectedChunk.CodeGenerator.Emit(OpCode.ADD);
        protectedChunk.CodeGenerator.Emit(OpCode.SETLOCAL_0);
        var protectedRegionEnd = protectedChunk.CodeGenerator.IP;
        protectedChunk.CodeGenerator.Emit(OpCode.RET);
        var protectedRegion = protectedChunk.AllocateProtectedRegion();
        protectedRegion.BodyStartAddress = protectedRegionStart;
        protectedRegion.BodyEndAddress = protectedRegionEnd;
        protectedRegion.HandlerAddress = protectedRegionEnd;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                branchChunk.ExecutionPlan.Operations.OfType<LocalAddOneExecutionOperation>(),
                Is.Empty
            );
            Assert.That(
                mismatchedLocalChunk.ExecutionPlan.Operations.OfType<LocalAddOneExecutionOperation>(),
                Is.Empty
            );
            Assert.That(
                protectedChunk.ExecutionPlan.Operations.OfType<LocalAddOneExecutionOperation>(),
                Is.Empty
            );
        }
    }

    [Test]
    public void LocalAccessWorkload_ContainsGetLocalFollowedByLoadOne()
    {
        const string source = """
            fn work() {
                rw val i = 0;
                rw val a = 0;
                rw val b = 0;
                rw val c = 0;
                while (i < 10) {
                    a = b + 1;
                    b = c + 1;
                    c = a + 1;
                    i += 1;
                }
                ret a + b + c;
            }
            """;
        var chunk = new Compiler().Compile(source, "local_access_candidate");
        var targetChunk = chunk["work"]!;
        var instructions = InstructionDecoder.Decode(targetChunk).Instructions;
        var candidateCount = Enumerable.Range(0, instructions.Count - 1)
            .Count(index => IsGetLocal(instructions[index].OpCode)
                && instructions[index + 1].OpCode == OpCode.LDONE);
        var plan = targetChunk.ExecutionPlan;
        var fusedOperations = plan.Operations
            .OfType<ReadAndLoadConstantExecutionOperation>()
            .ToArray();
        var fusedCount = fusedOperations.Length;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(candidateCount, Is.GreaterThanOrEqualTo(3));
            Assert.That(fusedCount, Is.GreaterThanOrEqualTo(3));
            Assert.That(targetChunk.UnfusedExecutionPlan.Operations.Count, Is.GreaterThan(
                targetChunk.ExecutionPlan.Operations.Count
            ));
            Assert.That(
                plan.GetOperationIndex(fusedOperations[0].SourceInstructionOffsets[0]),
                Is.EqualTo(
                    plan.GetOperationIndex(fusedOperations[0].SourceInstructionOffsets[1])
                )
            );
        }
    }

    [TestCase(OpCode.GETARG_0, 0)]
    [TestCase(OpCode.GETARG_B, 4)]
    [TestCase(OpCode.GETARG, 300)]
    [TestCase(OpCode.GETCLOSURE_0, 0)]
    [TestCase(OpCode.GETCLOSURE_B, 4)]
    [TestCase(OpCode.GETCLOSURE, 300)]
    public void ExecutionPlan_FusesArgumentAndClosureLoadOne(
        OpCode readOpCode,
        int operand
    )
    {
        using var chunk = CreateReadAndOneChunk(readOpCode, operand);

        var fusedOperation = chunk.ExecutionPlan.Operations
            .OfType<ReadAndLoadConstantExecutionOperation>()
            .SingleOrDefault();
        var expectedReadSource = readOpCode is OpCode.GETARG_0
            or OpCode.GETARG_B
            or OpCode.GETARG
            ? FusedReadSource.Argument
            : FusedReadSource.Closure;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(fusedOperation, Is.Not.Null);
            Assert.That(fusedOperation, Is.TypeOf<ReadAndLoadConstantExecutionOperation>());
            Assert.That(fusedOperation!.ReadSource, Is.EqualTo(expectedReadSource));
            Assert.That(fusedOperation.ReadIndex, Is.EqualTo(operand));
            Assert.That(fusedOperation.ConstantOpCode, Is.EqualTo(OpCode.LDONE));
            Assert.That(fusedOperation.SourceInstructionCount, Is.EqualTo(2));
        }

        var remappedOperation = (ReadAndLoadConstantExecutionOperation)
            fusedOperation!.WithMappedBranchTargets(targetOffset => targetOffset);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(remappedOperation, Is.TypeOf<ReadAndLoadConstantExecutionOperation>());
            Assert.That(remappedOperation.ReadSource, Is.EqualTo(expectedReadSource));
            Assert.That(remappedOperation.ReadIndex, Is.EqualTo(operand));
            Assert.That(remappedOperation.ConstantOpCode, Is.EqualTo(OpCode.LDONE));
        }
    }

    [Test]
    public void GeneratedArgumentAndClosureWorkloads_ContainFusionCandidates()
    {
        var compiler = new Compiler();
        var argumentChunk = compiler.Compile(
            "fn test(value) -> value + 1;",
            "argument_load_one_candidate"
        )["test"]!;
        var closureChunk = compiler.Compile("""
            fn test() {
                val captured = 1;
                val inner = fn() -> captured + 1;
                ret inner();
            }
            """, "closure_load_one_candidate")["test"]!.SubChunks[0];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                argumentChunk.ExecutionPlan.Operations.Any(operation =>
                    operation is ReadAndLoadConstantExecutionOperation
                    {
                        ReadSource: FusedReadSource.Argument
                    }),
                Is.True
            );
            Assert.That(
                closureChunk.ExecutionPlan.Operations.Any(operation =>
                    operation is ReadAndLoadConstantExecutionOperation
                    {
                        ReadSource: FusedReadSource.Closure
                    }),
                Is.True
            );
        }
    }

    [TestCase(OpCode.GETARG_0)]
    [TestCase(OpCode.GETCLOSURE_0)]
    public void ExecutionPlan_DoesNotFuseReadWithUnsupportedConstant(OpCode readOpCode)
    {
        using var chunk = CreateReadAndConstantChunk(readOpCode, 0, OpCode.LDZERO);

        Assert.That(
            chunk.ExecutionPlan.Operations.Any(operation =>
                operation is not DecodedBytecodeOperation),
            Is.False
        );
    }

    [TestCase(OpCode.GETARG_0)]
    [TestCase(OpCode.GETCLOSURE_0)]
    public void ExecutionPlan_RespectsBranchAndProtectedBoundariesForReadFusion(
        OpCode readOpCode
    )
    {
        using var branchChunk = CreateReadAndOneChunk(
            readOpCode,
            0,
            branchTargetAtLoadOne: true
        );
        using var protectedChunk = CreateReadAndOneChunk(
            readOpCode,
            0,
            protectedBoundaryAtLoadOne: true
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                branchChunk.ExecutionPlan.Operations.Any(operation =>
                    operation is not DecodedBytecodeOperation),
                Is.False
            );
            Assert.That(
                protectedChunk.ExecutionPlan.Operations.Any(operation =>
                    operation is not DecodedBytecodeOperation),
                Is.False
            );
        }
    }

    [TestCase(false, 1)]
    [TestCase(true, 2)]
    public void ExecutionPlan_FusesEachHeaderAndMapsItsExit(
        bool isKeyValue,
        int expectedLocalStoreCount
    )
    {
        var source = isKeyValue
            ? "fn work() { val values = { 1 }; each (rw val key, value : values) {} }"
            : "fn work() { val values = { 1 }; each (rw val value : values) {} }";
        using var rootChunk = new Compiler().Compile(source, "each_header_fusion_test");
        var chunk = rootChunk["work"]!;
        var plan = chunk.ExecutionPlan;
        var fusedOperation = plan.Operations.OfType<EachHeaderExecutionOperation>().Single();
        var branchTarget = fusedOperation.SourceInstructions[1].BranchTargets.Single();
        var remappedOperation = (EachHeaderExecutionOperation)
            fusedOperation.WithMappedBranchTargets(targetOffset => targetOffset + 1_000);
        var remappedBranchTarget = remappedOperation.SourceInstructions[1].BranchTargets.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(fusedOperation, Is.TypeOf<EachHeaderExecutionOperation>());
            Assert.That(
                fusedOperation.SourceInstructionCount,
                Is.EqualTo(expectedLocalStoreCount + 2)
            );
            Assert.That(fusedOperation.SourceInstructions[0].OpCode, Is.EqualTo(OpCode.NEXT));
            Assert.That(fusedOperation.SourceInstructions[1].OpCode, Is.EqualTo(OpCode.FJMP));
            Assert.That(
                fusedOperation.SourceInstructions.Skip(2).All(instruction =>
                    IsSetLocal(instruction.OpCode)),
                Is.True
            );
            Assert.That(fusedOperation.FirstLocalIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(
                fusedOperation.SecondLocalIndex,
                isKeyValue
                    ? Is.GreaterThan(fusedOperation.FirstLocalIndex)
                    : Is.Null
            );
            Assert.That(
                fusedOperation.SourceInstructionOffsets.All(offset =>
                    plan.GetOperationIndex(offset) == plan.GetOperationIndex(fusedOperation.ByteOffset)),
                Is.True
            );
            Assert.That(
                branchTarget.OperationIndex,
                Is.EqualTo(plan.GetOperationIndex(branchTarget.ByteOffset))
            );
            Assert.That(
                plan.Operations[branchTarget.OperationIndex].OpCode,
                Is.EqualTo(OpCode.EEND)
            );
            Assert.That(remappedOperation, Is.TypeOf<EachHeaderExecutionOperation>());
            Assert.That(remappedOperation.FirstLocalIndex, Is.EqualTo(fusedOperation.FirstLocalIndex));
            Assert.That(remappedOperation.SecondLocalIndex, Is.EqualTo(fusedOperation.SecondLocalIndex));
            Assert.That(remappedBranchTarget.ByteOffset, Is.EqualTo(branchTarget.ByteOffset));
            Assert.That(
                remappedBranchTarget.OperationIndex,
                Is.EqualTo(branchTarget.ByteOffset + 1_000)
            );
            Assert.That(
                chunk.UnfusedExecutionPlan.Operations.All(operation =>
                    operation is DecodedBytecodeOperation),
                Is.True
            );
        }
    }

    [Test]
    public void ExecutionPlan_DoesNotFuseEachHeaderAcrossInteriorTargetsOrProtectedBoundaries()
    {
        using var branchChunk = CreateEachHeaderChunk(
            branchTargetInsideHeader: true,
            protectedBoundaryInsideHeader: false
        );
        using var protectedChunk = CreateEachHeaderChunk(
            branchTargetInsideHeader: false,
            protectedBoundaryInsideHeader: true
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                branchChunk.ExecutionPlan.Operations.Any(operation =>
                    operation is EachHeaderExecutionOperation),
                Is.False
            );
            Assert.That(
                protectedChunk.ExecutionPlan.Operations.Any(operation =>
                    operation is EachHeaderExecutionOperation),
                Is.False
            );
        }
    }

    [Test]
    public void ExecutionPlan_MapsByteOffsetsAndBranchTargets()
    {
        using var chunk = new Chunk("execution_plan_test");
        var target = chunk.CreateLabel();
        chunk.CodeGenerator.Emit(OpCode.JUMP);
        chunk.CodeGenerator.EmitJumpTarget(target);
        chunk.CodeGenerator.Emit(OpCode.LDZERO);
        chunk.UpdateLabel(target, chunk.CodeGenerator.IP);
        chunk.CodeGenerator.Emit(OpCode.RET);

        var plan = chunk.ExecutionPlan;
        var remappedOperation = (DecodedBytecodeOperation)
            plan.Operations[0].WithMappedBranchTargets(targetOffset => targetOffset + 100);
        var remappedBranchTarget = remappedOperation.SourceInstructions[0].BranchTargets.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(plan.Operations.Count, Is.EqualTo(3));
            Assert.That(plan.GetOperationIndex(0), Is.EqualTo(0));
            Assert.That(plan.GetOperationIndex(5), Is.EqualTo(1));
            Assert.That(plan.GetOperationIndex(6), Is.EqualTo(2));
            Assert.That(plan.GetOperationIndex(7), Is.EqualTo(3));
            Assert.That(plan.TryGetOperationIndex(1, out _), Is.False);
            Assert.That(
                plan.Operations[0].SourceInstructions[0].BranchTargets.Single().ByteOffset,
                Is.EqualTo(6)
            );
            Assert.That(
                plan.Operations[0].SourceInstructions[0].BranchTargets.Single().OperationIndex,
                Is.EqualTo(2)
            );
            Assert.That(plan.Operations[0].SourceInstructionOffsets, Is.EqualTo(new[] { 0 }));
            Assert.That(remappedOperation, Is.TypeOf<DecodedBytecodeOperation>());
            Assert.That(remappedBranchTarget.ByteOffset, Is.EqualTo(6));
            Assert.That(remappedBranchTarget.OperationIndex, Is.EqualTo(106));
        }
    }

    [Test]
    public void ExecutionPlan_IsReusedAndSafelyPublishedToConcurrentReaders()
    {
        using var chunk = new Chunk("execution_plan_cache_test");
        chunk.CodeGenerator.Emit(OpCode.LDZERO);
        chunk.CodeGenerator.Emit(OpCode.RET);
        var plans = new ConcurrentBag<ExecutionPlan>();

        Parallel.For(0, 64, _ => plans.Add(chunk.ExecutionPlan));

        Assert.That(plans, Has.Count.EqualTo(64));
        Assert.That(plans.All(plan => ReferenceEquals(plan, plans.First())), Is.True);
    }

    [Test]
    public void ExecutionPlan_IsInvalidatedByCodeGenerationAndRewrite()
    {
        using var generatedChunk = new Chunk("execution_plan_generation_test");
        generatedChunk.CodeGenerator.Emit(OpCode.LDZERO);
        generatedChunk.CodeGenerator.Emit(OpCode.RET);
        var generatedPlan = generatedChunk.ExecutionPlan;

        generatedChunk.CodeGenerator.Emit(OpCode.NOOP);
        var extendedPlan = generatedChunk.ExecutionPlan;

        using var rewrittenChunk = new Chunk("execution_plan_rewrite_test");
        rewrittenChunk.CodeGenerator.Emit(OpCode.NOOP);
        rewrittenChunk.CodeGenerator.Emit(OpCode.RET);
        var originalPlan = rewrittenChunk.ExecutionPlan;

        rewrittenChunk.RewriteCode(
            [(byte)OpCode.RET],
            new Dictionary<int, int>
            {
                [0] = 0,
                [1] = 0,
                [2] = 1
            },
            new Dictionary<int, int>()
        );
        var rewrittenPlan = rewrittenChunk.ExecutionPlan;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(extendedPlan, Is.Not.SameAs(generatedPlan));
            Assert.That(extendedPlan.Operations.Count, Is.EqualTo(3));
            Assert.That(rewrittenPlan, Is.Not.SameAs(originalPlan));
            Assert.That(rewrittenPlan.Operations.Single().OpCode, Is.EqualTo(OpCode.RET));
        }
    }

    [Test]
    public void Fusion_DoesNotCrossBranchTargetsOrProtectedRegionBoundaries()
    {
        using var branchChunk = new Chunk("execution_plan_branch_boundary_test");
        var branchTarget = branchChunk.CreateLabel();
        branchChunk.CodeGenerator.Emit(OpCode.JUMP);
        branchChunk.CodeGenerator.EmitJumpTarget(branchTarget);
        branchChunk.CodeGenerator.Emit(OpCode.GETLOCAL_0);
        branchChunk.UpdateLabel(branchTarget, branchChunk.CodeGenerator.IP);
        branchChunk.CodeGenerator.Emit(OpCode.LDONE);
        branchChunk.CodeGenerator.Emit(OpCode.RET);

        using var protectedChunk = new Chunk("execution_plan_protected_boundary_test");
        protectedChunk.CodeGenerator.Emit(OpCode.GETLOCAL_0);
        var protectedRegionStart = protectedChunk.CodeGenerator.IP;
        protectedChunk.CodeGenerator.Emit(OpCode.LDONE);
        var protectedRegionEnd = protectedChunk.CodeGenerator.IP;
        protectedChunk.CodeGenerator.Emit(OpCode.RET);
        var planWithoutRegion = protectedChunk.ExecutionPlan;
        var protectedRegion = protectedChunk.AllocateProtectedRegion();
        protectedRegion.BodyStartAddress = protectedRegionStart;
        protectedRegion.BodyEndAddress = protectedRegionEnd;
        protectedRegion.HandlerAddress = protectedRegionEnd;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                planWithoutRegion.Operations.Any(operation =>
                    operation is ReadAndLoadConstantExecutionOperation),
                Is.True
            );
            Assert.That(
                branchChunk.ExecutionPlan.Operations.Any(operation =>
                    operation is ReadAndLoadConstantExecutionOperation),
                Is.False
            );
            Assert.That(
                protectedChunk.ExecutionPlan.Operations.Any(operation =>
                    operation is ReadAndLoadConstantExecutionOperation),
                Is.False
            );
            Assert.That(protectedChunk.ExecutionPlan, Is.Not.SameAs(planWithoutRegion));
        }
    }

    [Test]
    public void PublicCodeAccess_CannotMutateExecutionPlanOrSerializedCode()
    {
        var sourceCode = new[] { (byte)OpCode.LDZERO, (byte)OpCode.RET };
        using var chunk = new Chunk("execution_plan_snapshot_test", sourceCode);
        var plan = chunk.ExecutionPlan;

        sourceCode[0] = (byte)OpCode.RET;
        var publicCode = chunk.Code;
        publicCode[0] = (byte)OpCode.RET;

        using var serialized = new MemoryStream();
        chunk.Serialize(serialized);
        serialized.Position = 0;
        using var deserialized = Chunk.Deserialize(serialized, out _, out _);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(chunk.ExecutionPlan, Is.SameAs(plan));
            Assert.That(
                chunk.CanonicalCode,
                Is.EqualTo(new[] { (byte)OpCode.LDZERO, (byte)OpCode.RET })
            );
            Assert.That(deserialized.CanonicalCode, Is.EqualTo(chunk.CanonicalCode));
        }
    }

    private static bool IsGetLocal(OpCode opCode)
        => opCode is OpCode.GETLOCAL
            or OpCode.GETLOCAL_0
            or OpCode.GETLOCAL_1
            or OpCode.GETLOCAL_2
            or OpCode.GETLOCAL_3
            or OpCode.GETLOCAL_B;

    private static bool IsSetLocal(OpCode opCode)
        => opCode is OpCode.SETLOCAL
            or OpCode.SETLOCAL_0
            or OpCode.SETLOCAL_1
            or OpCode.SETLOCAL_2
            or OpCode.SETLOCAL_3
            or OpCode.SETLOCAL_B;

    private static Chunk CreateEachHeaderChunk(
        bool branchTargetInsideHeader,
        bool protectedBoundaryInsideHeader
    )
    {
        var chunk = new Chunk("each_header_boundary_test");
        var exit = chunk.CreateLabel();
        var interior = chunk.CreateLabel();
        if (branchTargetInsideHeader)
        {
            chunk.CodeGenerator.Emit(OpCode.JUMP);
            chunk.CodeGenerator.EmitJumpTarget(interior);
        }

        chunk.CodeGenerator.Emit(OpCode.EACH);
        chunk.CodeGenerator.Emit(OpCode.NEXT, 0);
        chunk.CodeGenerator.Emit(OpCode.FJMP);
        chunk.CodeGenerator.EmitJumpTarget(exit);
        var localStoreOffset = chunk.CodeGenerator.IP;
        if (branchTargetInsideHeader)
        {
            chunk.UpdateLabel(interior, localStoreOffset);
        }
        chunk.CodeGenerator.Emit(OpCode.SETLOCAL, 0);
        var headerEndOffset = chunk.CodeGenerator.IP;
        chunk.UpdateLabel(exit, headerEndOffset);
        chunk.CodeGenerator.Emit(OpCode.EEND);
        chunk.CodeGenerator.Emit(OpCode.RET);

        if (protectedBoundaryInsideHeader)
        {
            var protectedRegion = chunk.AllocateProtectedRegion();
            protectedRegion.BodyStartAddress = localStoreOffset;
            protectedRegion.BodyEndAddress = localStoreOffset;
            protectedRegion.HandlerAddress = localStoreOffset;
        }

        return chunk;
    }

    private static Chunk CreateReadAndOneChunk(
        OpCode readOpCode,
        int operand,
        bool branchTargetAtLoadOne = false,
        bool protectedBoundaryAtLoadOne = false,
        OpCode constantOpCode = OpCode.LDONE
    )
    {
        var chunk = new Chunk($"execution_plan_{readOpCode}_load_one_test");
        var branchTarget = chunk.CreateLabel();
        if (branchTargetAtLoadOne)
        {
            chunk.CodeGenerator.Emit(OpCode.JUMP);
            chunk.CodeGenerator.EmitJumpTarget(branchTarget);
        }

        if (readOpCode is OpCode.GETARG_0
            or OpCode.GETARG_1
            or OpCode.GETARG_2
            or OpCode.GETARG_3
            or OpCode.GETCLOSURE_0
            or OpCode.GETCLOSURE_1
            or OpCode.GETCLOSURE_2
            or OpCode.GETCLOSURE_3)
        {
            chunk.CodeGenerator.Emit(readOpCode);
        }
        else if (readOpCode is OpCode.GETARG_B or OpCode.GETCLOSURE_B)
        {
            chunk.CodeGenerator.Emit(readOpCode, (byte)operand);
        }
        else
        {
            chunk.CodeGenerator.Emit(readOpCode);
            chunk.CodeGenerator.Emit(operand);
        }

        if (branchTargetAtLoadOne)
        {
            chunk.UpdateLabel(branchTarget, chunk.CodeGenerator.IP);
        }

        var protectedRegionStart = chunk.CodeGenerator.IP;
        chunk.CodeGenerator.Emit(constantOpCode);
        var protectedRegionEnd = chunk.CodeGenerator.IP;
        chunk.CodeGenerator.Emit(OpCode.RET);
        if (protectedBoundaryAtLoadOne)
        {
            var protectedRegion = chunk.AllocateProtectedRegion();
            protectedRegion.BodyStartAddress = protectedRegionStart;
            protectedRegion.BodyEndAddress = protectedRegionEnd;
            protectedRegion.HandlerAddress = protectedRegionEnd;
        }

        return chunk;
    }

    private static Chunk CreateReadAndConstantChunk(
        OpCode readOpCode,
        int operand,
        OpCode constantOpCode
    )
    {
        return CreateReadAndOneChunk(
            readOpCode,
            operand,
            constantOpCode: constantOpCode
        );
    }
}