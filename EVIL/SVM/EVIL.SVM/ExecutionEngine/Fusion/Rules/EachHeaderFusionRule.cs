namespace EVIL.SVM.ExecutionEngine.Fusion.Rules;

using System;
using System.Collections.Generic;
using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Fusion;
using EVIL.SVM.ExecutionEngine.Fusion.Operations;

internal sealed class EachHeaderFusionRule : IExecutionPlanFusionRule
{
    public bool TryFuse(
        IReadOnlyList<DecodedExecutionOperation> operations,
        int index,
        ExecutionPlanFusionContext context,
        out DecodedExecutionOperation fusedOperation)
    {
        fusedOperation = null!;
        if (index < 0 || operations.Count - index < 3)
        {
            return false;
        }

        var next = operations[index];
        var conditionalExit = operations[index + 1];
        if (!IsSingleBytecodeInstruction(next, OpCode.NEXT)
            || !IsSingleBytecodeInstruction(conditionalExit, OpCode.FJMP)
            || conditionalExit.SourceInstructions[0].BranchTargetByteOffsets.Count != 1
            || next.SourceInstructions[0].Operands.Count != 1
            || next.SourceInstructions[0].Operands[0].RawValue is not int nextMode
            || nextMode is not 0 and not 1)
        {
            return false;
        }

        var isKeyValue = nextMode == 1;
        var localStoreCount = isKeyValue 
            ? 2
            : 1;
        
        if (index + 2 + localStoreCount > operations.Count)
        {
            return false;
        }

        var localStoreInstructions = new DecodedExecutionOperation[localStoreCount];
        var localIndexes = new int[localStoreCount];
        for (var storeIndex = 0; storeIndex < localStoreCount; storeIndex++)
        {
            var localStore = operations[index + 2 + storeIndex];
            if (localStore is not DecodedBytecodeOperation
                || localStore.SourceInstructionCount != 1
                || !TryGetLocalIndex(localStore.SourceInstructions[0], out localIndexes[storeIndex]))
            {
                return false;
            }

            localStoreInstructions[storeIndex] = localStore;
        }

        var sourceInstructions = new[]
        {
            next.SourceInstructions[0],
            conditionalExit.SourceInstructions[0]
        }.Concat(localStoreInstructions.SelectMany(
            operation => operation.SourceInstructions
        )).ToArray();

        for (var sourceIndex = 1; sourceIndex < sourceInstructions.Length; sourceIndex++)
        {
            if (context.BranchTargetOffsets.Contains(sourceInstructions[sourceIndex].ByteOffset))
            {
                return false;
            }
        }

        if (HasProtectedRegionBoundary(
            context.ProtectedRegionBoundaries,
            sourceInstructions[0].ByteOffset,
            sourceInstructions[^1].ByteEnd))
        {
            return false;
        }

        fusedOperation = new EachHeaderExecutionOperation(
            sourceInstructions,
            localIndexes[0],
            isKeyValue ? localIndexes[1] : null
        );

        return true;
    }

    private static bool IsSingleBytecodeInstruction(
        DecodedExecutionOperation operation,
        OpCode opCode)
    {
        return operation is DecodedBytecodeOperation
               && operation.SourceInstructionCount == 1
               && operation.OpCode == opCode;
    }

    private static bool TryGetLocalIndex(
        DecodedExecutionInstruction instruction,
        out int localIndex)
    {
        switch (instruction.OpCode)
        {
            case OpCode.SETLOCAL_0:
                localIndex = 0;
                return true;

            case OpCode.SETLOCAL_1:
                localIndex = 1;
                return true;

            case OpCode.SETLOCAL_2:
                localIndex = 2;
                return true;

            case OpCode.SETLOCAL_3:
                localIndex = 3;
                return true;

            case OpCode.SETLOCAL_B:
            case OpCode.SETLOCAL:
            {
                if (instruction.Operands.Count == 1)
                {
                    localIndex = Convert.ToInt32(instruction.Operands[0].RawValue);
                    return true;
                }

                break;
            }
        }

        localIndex = -1;
        return false;
    }

    private static bool HasProtectedRegionBoundary(
        IReadOnlySet<int> boundaries,
        int firstInstructionOffset,
        int operationEndOffset)
    {
        foreach (var boundary in boundaries)
        {
            if (boundary > firstInstructionOffset && boundary < operationEndOffset)
            {
                return true;
            }
        }

        return false;
    }
}