namespace EVIL.SVM.ExecutionEngine.Fusion;

using System;
using System.Collections.Generic;
using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;

internal sealed class DecodedExecutionOperation
{
    internal OpCode OpCode => SourceInstructions[0].OpCode;
    internal int ByteOffset => SourceInstructions[0].ByteOffset;
    internal int ByteLength => SourceInstructions[^1].ByteEnd - ByteOffset;
    internal int ByteEnd => ByteOffset + ByteLength;
    internal int SourceInstructionCount => SourceInstructions.Count;
    
    internal ExecutionOperationKind Kind { get; }
    
    internal IReadOnlyList<int> SourceInstructionOffsets { get; }
    internal IReadOnlyList<DecodedExecutionInstruction> SourceInstructions { get; }
    
    internal FusedReadSource FusedReadSource { get; }
    internal int FusedReadIndex { get; }
    internal OpCode FusedConstantOpCode { get; }

    internal DecodedExecutionOperation(
        DecodedExecutionInstruction[] sourceInstructions,
        ExecutionOperationKind kind,
        FusedReadSource fusedReadSource = FusedReadSource.Local,
        int fusedReadIndex = -1,
        OpCode fusedConstantOpCode = OpCode.NOOP
    )
    {
        if (sourceInstructions.Length == 0)
        {
            throw new ArgumentException("An execution operation must have a source instruction.");
        }

        SourceInstructions = Array.AsReadOnly(sourceInstructions);
        
        SourceInstructionOffsets = Array.AsReadOnly(
            sourceInstructions.Select(instruction => instruction.ByteOffset).ToArray()
        );
        
        Kind = kind;
        FusedReadSource = fusedReadSource;
        FusedReadIndex = fusedReadIndex;
        FusedConstantOpCode = fusedConstantOpCode;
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
        
        return new DecodedExecutionOperation(
            sourceInstructions,
            Kind,
            FusedReadSource,
            FusedReadIndex,
            FusedConstantOpCode
        );
    }
}