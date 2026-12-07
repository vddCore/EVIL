namespace EVIL.SVM.ExecutionEngine.Fusion.Rules;

using System.Collections.Generic;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Fusion;
using EVIL.SVM.ExecutionEngine.Fusion.Operations;

internal sealed class LessThanBranchFusionRule : IExecutionPlanFusionRule
{
    public bool TryFuse(
        IReadOnlyList<DecodedExecutionOperation> operations,
        int index,
        ExecutionPlanFusionContext context,
        out DecodedExecutionOperation fusedOperation)
    {
        fusedOperation = null!;
        if (index < 0 || operations.Count - index < 2)
        {
            return false;
        }

        var comparison = operations[index];
        var conditionalBranch = operations[index + 1];
        
        if (!IsSingleBytecodeInstruction(comparison, OpCode.CLT)
            || !IsSingleBytecodeInstruction(conditionalBranch, OpCode.FJMP)
            || conditionalBranch.SourceInstructions[0].BranchTargetByteOffsets.Count != 1)
        {
            return false;
        }

        var sourceInstructions = new[]
        {
            comparison.SourceInstructions[0],
            conditionalBranch.SourceInstructions[0]
        };

        if (context.BranchTargetOffsets.Contains(sourceInstructions[1].ByteOffset)
            || HasProtectedRegionBoundary(
                context.ProtectedRegionBoundaries,
                sourceInstructions[0].ByteOffset,
                sourceInstructions[1].ByteEnd
            ))
        {
            return false;
        }

        fusedOperation = new LessThanBranchExecutionOperation(sourceInstructions);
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