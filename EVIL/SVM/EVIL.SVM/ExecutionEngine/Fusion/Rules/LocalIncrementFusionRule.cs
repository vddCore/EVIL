namespace EVIL.SVM.ExecutionEngine.Fusion.Rules;

using System;
using System.Collections.Generic;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Fusion;
using EVIL.SVM.ExecutionEngine.Fusion.Operations;

internal sealed class LocalIncrementFusionRule : IExecutionPlanFusionRule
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

        var localRead = operations[index];
        var increment = operations[index + 1];
        var localStore = operations[index + 2];
        
        if (!IsSingleBytecodeInstruction(localRead)
            || !IsSingleBytecodeInstruction(increment)
            || !IsSingleBytecodeInstruction(localStore)
            || increment.OpCode != OpCode.INC
            || !TryGetLocalIndex(localRead.SourceInstructions[0], true, out var readIndex)
            || !TryGetLocalIndex(localStore.SourceInstructions[0], false, out var storeIndex)
            || readIndex != storeIndex)
        {
            return false;
        }

        var sourceInstructions = new[]
        {
            localRead.SourceInstructions[0],
            increment.SourceInstructions[0],
            localStore.SourceInstructions[0]
        };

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
            sourceInstructions[^1].ByteEnd
        ))
        {
            return false;
        }

        fusedOperation = new LocalIncrementExecutionOperation(sourceInstructions, readIndex);
        return true;
    }

    private static bool IsSingleBytecodeInstruction(DecodedExecutionOperation operation)
        => operation is DecodedBytecodeOperation && operation.SourceInstructionCount == 1;

    private static bool TryGetLocalIndex(
        DecodedExecutionInstruction instruction,
        bool isRead,
        out int localIndex
    )
    {
        switch (instruction.OpCode)
        {
            case OpCode.GETLOCAL_0 when isRead:
            case OpCode.SETLOCAL_0 when !isRead:
                localIndex = 0;
                return true;

            case OpCode.GETLOCAL_1 when isRead:
            case OpCode.SETLOCAL_1 when !isRead:
                localIndex = 1;
                return true;

            case OpCode.GETLOCAL_2 when isRead:
            case OpCode.SETLOCAL_2 when !isRead:
                localIndex = 2;
                return true;

            case OpCode.GETLOCAL_3 when isRead:
            case OpCode.SETLOCAL_3 when !isRead:
                localIndex = 3;
                return true;

            case OpCode.GETLOCAL_B when isRead:
            case OpCode.GETLOCAL when isRead:
            case OpCode.SETLOCAL_B when !isRead:
            case OpCode.SETLOCAL when !isRead:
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
        int operationEndOffset
    )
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