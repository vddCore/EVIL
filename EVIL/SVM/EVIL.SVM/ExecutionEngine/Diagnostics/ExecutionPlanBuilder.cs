namespace EVIL.SVM.ExecutionEngine.Diagnostics;

using System.IO;
using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;
using EVIL.SVM.ExecutionEngine.Fusion;

internal static class ExecutionPlanBuilder
{
    internal static ExecutionPlan Build(Chunk chunk, byte[] code, bool applyFusion)
    {
        var instructions = InstructionDecoder.Decode(
            chunk,
            code
        ).Instructions;
        
        var sourceInstructionOffsets = Enumerable.Repeat(-1, code.Length + 1).ToArray();

        for (var i = 0; i < instructions.Count; i++)
        {
            var instruction = instructions[i];
            
            if ((uint)instruction.Offset >= (uint)code.Length
                || sourceInstructionOffsets[instruction.Offset] >= 0)
            {
                throw new InvalidDataException(
                    $"Invalid instruction boundary at byte offset {instruction.Offset}."
                );
            }

            sourceInstructionOffsets[instruction.Offset] = i;
        }

        var branchTargetOffsets = instructions
            .SelectMany(instruction => instruction.BranchTargets)
            .Select(target => target.TargetOffset)
            .ToHashSet();
        
        var operations = instructions
            .Select(instruction => new DecodedExecutionOperation(
                [new DecodedExecutionInstruction(instruction)],
                ExecutionOperationKind.Bytecode
            )
        ).ToArray();

        if (applyFusion)
        {
            var protectedRegionBoundaries = chunk.ProtectedRegions
                .SelectMany(region => new[]
                {
                    region.BodyStartAddress,
                    region.BodyEndAddress,
                    region.HandlerAddress
                })
                .ToHashSet();
            
            operations = ExecutionPlanFusionPipeline.Apply(
                operations,
                new ExecutionPlanFusionContext(
                    branchTargetOffsets,
                    protectedRegionBoundaries
                )
            );
        }

        var byteOffsetToOperationIndex = Enumerable.Repeat(-1, code.Length + 1).ToArray();
        for (var operationIndex = 0; operationIndex < operations.Length; operationIndex++)
        {
            foreach (var sourceInstructionOffset in operations[operationIndex].SourceInstructionOffsets)
            {
                if ((uint)sourceInstructionOffset >= (uint)code.Length
                    || byteOffsetToOperationIndex[sourceInstructionOffset] >= 0)
                {
                    throw new InvalidDataException(
                        $"Invalid source instruction boundary at byte offset {sourceInstructionOffset}."
                    );
                }

                byteOffsetToOperationIndex[sourceInstructionOffset] = operationIndex;
            }
        }

        byteOffsetToOperationIndex[code.Length] = operations.Length;
        var mappedOperations = operations
            .Select(operation => operation.WithMappedBranchTargets(targetOffset =>
            {
                if ((uint)targetOffset >= (uint)byteOffsetToOperationIndex.Length
                    || byteOffsetToOperationIndex[targetOffset] < 0)
                {
                    throw new InvalidDataException(
                        $"Branch target {targetOffset} is not an instruction boundary."
                    );
                }

                return byteOffsetToOperationIndex[targetOffset];
            })
        ).ToArray();

        return new ExecutionPlan(mappedOperations, byteOffsetToOperationIndex);
    }
}