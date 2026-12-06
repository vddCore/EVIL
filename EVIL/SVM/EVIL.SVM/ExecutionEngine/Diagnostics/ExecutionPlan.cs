namespace EVIL.SVM.ExecutionEngine.Diagnostics;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using EVIL.SVM.ExecutionEngine.Fusion;

internal sealed class ExecutionPlan
{
    private readonly int[] _byteOffsetToOperationIndex;
    private readonly ReadOnlyCollection<DecodedExecutionOperation> _operations;

    internal IReadOnlyList<DecodedExecutionOperation> Operations => _operations;
    internal int CodeLength => _byteOffsetToOperationIndex.Length - 1;
    internal bool HasFusion { get; }

    internal ExecutionPlan(
        DecodedExecutionOperation[] operations,
        int[] byteOffsetToOperationIndex
    )
    {
        _operations = Array.AsReadOnly(operations);
        _byteOffsetToOperationIndex = byteOffsetToOperationIndex;
        HasFusion = Array.Exists(
            operations,
            operation => operation.Kind != ExecutionOperationKind.Bytecode
        );
    }

    internal bool TryGetOperationIndex(int byteOffset, out int operationIndex)
    {
        if ((uint)byteOffset >= (uint)_byteOffsetToOperationIndex.Length)
        {
            operationIndex = -1;
            return false;
        }

        operationIndex = _byteOffsetToOperationIndex[byteOffset];
        return operationIndex >= 0;
    }

    internal int GetOperationIndex(int byteOffset)
    {
        if (!TryGetOperationIndex(byteOffset, out var operationIndex))
        {
            throw new ArgumentOutOfRangeException(
                nameof(byteOffset),
                $"Byte offset {byteOffset} is not an instruction boundary in this plan."
            );
        }

        return operationIndex;
    }
}