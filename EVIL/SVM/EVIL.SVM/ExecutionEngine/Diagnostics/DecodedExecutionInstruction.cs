namespace EVIL.SVM.ExecutionEngine.Diagnostics;

using System;
using System.Collections.Generic;
using System.Linq;
using EVIL.Core.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;

internal sealed class DecodedExecutionInstruction
{
    private readonly IReadOnlyList<InstructionOperand> _operands;
    private readonly IReadOnlyList<int> _branchTargetByteOffsets;

    internal int ByteEnd => ByteOffset + ByteLength;
    internal IReadOnlyList<InstructionOperand> Operands => _operands;
    internal IReadOnlyList<int> BranchTargetByteOffsets => _branchTargetByteOffsets;
    
    internal OpCode OpCode { get; }
    internal int ByteOffset { get; }
    internal int ByteLength { get; }
    internal IReadOnlyList<ExecutionPlanBranchTarget> BranchTargets { get; }

    internal SourceLocation Location { get; }

    internal DecodedExecutionInstruction(Instruction instruction)
    {
        OpCode = instruction.OpCode;
        ByteOffset = instruction.Offset;
        ByteLength = instruction.Length;
        _operands = Array.AsReadOnly([..instruction.Operands]);
        _branchTargetByteOffsets = Array.AsReadOnly(
            instruction.BranchTargets
                .Select(target => target.TargetOffset)
                .ToArray()
        );
        BranchTargets = Array.AsReadOnly(Array.Empty<ExecutionPlanBranchTarget>());
        Location = instruction.Location;
    }

    private DecodedExecutionInstruction(
        OpCode opCode,
        int byteOffset,
        int byteLength,
        IReadOnlyList<InstructionOperand> operands,
        IReadOnlyList<int> branchTargetByteOffsets,
        ExecutionPlanBranchTarget[] branchTargets,
        SourceLocation location
    )
    {
        OpCode = opCode;
        ByteOffset = byteOffset;
        ByteLength = byteLength;
        _operands = operands;
        _branchTargetByteOffsets = branchTargetByteOffsets;
        BranchTargets = Array.AsReadOnly(branchTargets);
        Location = location;
    }

    internal DecodedExecutionInstruction WithMappedBranchTargets(Func<int, int> mapTarget)
    {
        var branchTargets = new ExecutionPlanBranchTarget[_branchTargetByteOffsets.Count];
        for (var i = 0; i < branchTargets.Length; i++)
        {
            var byteOffset = _branchTargetByteOffsets[i];
            branchTargets[i] = new ExecutionPlanBranchTarget(byteOffset, mapTarget(byteOffset));
        }

        return new DecodedExecutionInstruction(
            OpCode,
            ByteOffset,
            ByteLength,
            _operands,
            _branchTargetByteOffsets,
            branchTargets,
            Location
        );
    }
}