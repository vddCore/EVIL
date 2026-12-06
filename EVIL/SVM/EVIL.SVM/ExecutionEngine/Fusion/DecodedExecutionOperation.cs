namespace EVIL.SVM.ExecutionEngine.Fusion;

using System;
using System.Collections.Generic;
using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;

internal abstract class DecodedExecutionOperation
{
    internal OpCode OpCode => SourceInstructions[0].OpCode;
    internal int ByteOffset => SourceInstructions[0].ByteOffset;
    internal int ByteLength => SourceInstructions[^1].ByteEnd - ByteOffset;
    internal int ByteEnd => ByteOffset + ByteLength;
    internal int SourceInstructionCount => SourceInstructions.Count;

    internal IReadOnlyList<int> SourceInstructionOffsets { get; }
    internal IReadOnlyList<DecodedExecutionInstruction> SourceInstructions { get; }

    protected DecodedExecutionOperation(DecodedExecutionInstruction[] sourceInstructions)
    {
        if (sourceInstructions.Length == 0)
        {
            throw new ArgumentException("An execution operation must have a source instruction.");
        }

        SourceInstructions = Array.AsReadOnly(sourceInstructions);
        
        SourceInstructionOffsets = Array.AsReadOnly(
            sourceInstructions.Select(
                instruction => instruction.ByteOffset
            ).ToArray()
        );
    }

    internal DecodedExecutionInstruction GetSourceInstruction(int byteOffset)
    {
        foreach (var instruction in SourceInstructions)
        {
            if (instruction.ByteOffset == byteOffset)
            {
                return instruction;
            }
        }

        throw new ArgumentOutOfRangeException(
            nameof(byteOffset),
            $"Byte offset {byteOffset} is not a source instruction boundary in this operation."
        );
    }

    internal DecodedExecutionOperation WithMappedBranchTargets(Func<int, int> mapTarget)
    {
        var sourceInstructions = SourceInstructions
            .Select(instruction => instruction.WithMappedBranchTargets(mapTarget))
            .ToArray();

        return WithSourceInstructions(sourceInstructions);
    }

    protected abstract DecodedExecutionOperation WithSourceInstructions(
        DecodedExecutionInstruction[] sourceInstructions
    );
}