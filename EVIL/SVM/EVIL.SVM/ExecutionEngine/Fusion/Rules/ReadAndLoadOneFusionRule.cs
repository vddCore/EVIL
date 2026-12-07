namespace EVIL.SVM.ExecutionEngine.Fusion.Rules;

using System;
using System.Collections.Generic;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Fusion;
using EVIL.SVM.ExecutionEngine.Fusion.Operations;

internal abstract class ReadAndLoadOneFusionRule : IExecutionPlanFusionRule
{
    protected abstract FusedReadSource ReadSource { get; }

    public bool TryFuse(
        IReadOnlyList<DecodedExecutionOperation> operations,
        int index,
        ExecutionPlanFusionContext context,
        out DecodedExecutionOperation fusedOperation)
    {
        fusedOperation = null!;
        if ((uint)index >= (uint)(operations.Count - 1))
        {
            return false;
        }

        var read = operations[index];
        var loadOne = operations[index + 1];
        
        if (read is not DecodedBytecodeOperation
            || loadOne is not DecodedBytecodeOperation
            || read.SourceInstructionCount != 1
            || loadOne.SourceInstructionCount != 1
            || loadOne.OpCode != OpCode.LDONE
            || read.SourceInstructions[0].BranchTargetByteOffsets.Count != 0
            || loadOne.SourceInstructions[0].BranchTargetByteOffsets.Count != 0
            || !TryGetReadIndex(read.SourceInstructions[0], ReadSource, out var readIndex))
        {
            return false;
        }

        var loadOneOffset = loadOne.ByteOffset;
        if (context.BranchTargetOffsets.Contains(loadOneOffset)
            || HasProtectedRegionBoundary(
                context.ProtectedRegionBoundaries,
                read.ByteOffset,
                loadOneOffset
            ))
        {
            return false;
        }

        fusedOperation = new ReadAndLoadConstantExecutionOperation(
            [.. read.SourceInstructions, .. loadOne.SourceInstructions],
            ReadSource,
            readIndex,
            loadOne.OpCode
        );
        
        return true;
    }

    private static bool TryGetReadIndex(
        DecodedExecutionInstruction instruction,
        FusedReadSource readSource,
        out int index)
    {
        return readSource switch
        {
            FusedReadSource.Local => TryGetReadIndex(
                instruction,
                OpCode.GETLOCAL_0,
                OpCode.GETLOCAL_1,
                OpCode.GETLOCAL_2,
                OpCode.GETLOCAL_3,
                OpCode.GETLOCAL_B,
                OpCode.GETLOCAL,
                out index
            ),
            
            FusedReadSource.Argument => TryGetReadIndex(
                instruction,
                OpCode.GETARG_0,
                OpCode.GETARG_1,
                OpCode.GETARG_2,
                OpCode.GETARG_3,
                OpCode.GETARG_B,
                OpCode.GETARG,
                out index
            ),
            
            FusedReadSource.Closure => TryGetReadIndex(
                instruction,
                OpCode.GETCLOSURE_0,
                OpCode.GETCLOSURE_1,
                OpCode.GETCLOSURE_2,
                OpCode.GETCLOSURE_3,
                OpCode.GETCLOSURE_B,
                OpCode.GETCLOSURE,
                out index
            ),
            _ => SetInvalidIndex(out index)
        };
    }

    private static bool TryGetReadIndex(
        DecodedExecutionInstruction instruction,
        OpCode compact0,
        OpCode compact1,
        OpCode compact2,
        OpCode compact3,
        OpCode byteOperand,
        OpCode intOperand,
        out int index)
    {
        if (instruction.OpCode == compact0)
        {
            index = 0;
            return true;
        }

        if (instruction.OpCode == compact1)
        {
            index = 1;
            return true;
        }

        if (instruction.OpCode == compact2)
        {
            index = 2;
            return true;
        }

        if (instruction.OpCode == compact3)
        {
            index = 3;
            return true;
        }

        if (instruction.OpCode == byteOperand || instruction.OpCode == intOperand)
        {
            index = Convert.ToInt32(
                instruction.Operands[0].RawValue
            );
            return true;
        }

        index = -1;
        return false;
    }

    private static bool SetInvalidIndex(out int index)
    {
        index = -1;
        return false;
    }

    private static bool HasProtectedRegionBoundary(
        IReadOnlySet<int> boundaries,
        int firstInstructionOffset,
        int secondInstructionOffset)
    {
        foreach (var boundary in boundaries)
        {
            if (boundary > firstInstructionOffset && boundary <= secondInstructionOffset)
            {
                return true;
            }
        }

        return false;
    }
}