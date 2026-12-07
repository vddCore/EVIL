namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using System;
using System.Collections.Generic;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;
using EVIL.SVM.TranslationEngine.Optimization;

internal sealed class BranchThreadingOptimizer : IBytecodeOptimizer
{
    public void Optimize(BytecodeOptimizationContext context)
    {
        var instructions = context.Instructions;
        var indexByOffset = new Dictionary<int, int>(instructions.Count);
        for (var i = 0; i < instructions.Count; i++)
        {
            indexByOffset[instructions[i].Offset] = i;
        }

        foreach (var instruction in instructions)
        {
            if (!instruction.IsBranch || instruction.TargetOffset is not { } targetOffset)
            {
                continue;
            }

            var threadedTarget = TryGetThreadedTarget(
                context,
                instruction,
                targetOffset,
                indexByOffset
            );
            
            if (threadedTarget is not { } target || target == targetOffset)
            {
                continue;
            }

            var instructionIndex = indexByOffset[instruction.Offset];
            
            context.ReplaceInstructions(
                instructionIndex,
                1,
                BytecodeInstructionEncoder.EncodeJump(
                    context.Chunk,
                    instruction.OpCode,
                    target
                )
            );
        }
    }

    private static int? TryGetThreadedTarget(
        BytecodeOptimizationContext context,
        Instruction branch,
        int targetOffset,
        Dictionary<int, int> indexByOffset)
    {
        var codeLength = context.Chunk.CanonicalCode.Length;
        var visitedOffsets = new HashSet<int> { branch.Offset };
        var sourceOffset = branch.Offset;
        var threadedTarget = targetOffset;
        var hasTrampoline = false;

        while (true)
        {
            if (threadedTarget == codeLength)
            {
                return hasTrampoline
                    && !CrossesProtectedRegionBoundary(
                        context.Chunk,
                        sourceOffset,
                        threadedTarget
                    )
                ? threadedTarget
                : null;
            }

            if (!indexByOffset.TryGetValue(threadedTarget, out var targetIndex)
                || !visitedOffsets.Add(threadedTarget))
            {
                return null;
            }

            var targetInstruction = context.Instructions[targetIndex];
            if (!hasTrampoline && targetInstruction.OpCode != OpCode.JUMP)
            {
                return null;
            }

            if (CrossesProtectedRegionBoundary(
                    context.Chunk,
                    sourceOffset,
                    threadedTarget
                ))
            {
                return null;
            }

            if (targetInstruction.OpCode != OpCode.JUMP)
            {
                return threadedTarget;
            }

            if (targetInstruction.TargetOffset is not { } nextTargetOffset)
            {
                return null;
            }

            hasTrampoline = true;
            sourceOffset = threadedTarget;
            threadedTarget = nextTargetOffset;
        }
    }

    private static bool CrossesProtectedRegionBoundary(
        Chunk chunk,
        int sourceOffset,
        int targetOffset)
    {
        foreach (var region in chunk.ProtectedRegions)
        {
            var sourceInBody = sourceOffset >= region.BodyStartAddress
                            && sourceOffset < region.BodyEndAddress;
            
            var targetInBody = targetOffset >= region.BodyStartAddress
                            && targetOffset < region.BodyEndAddress;
            
            if (sourceInBody != targetInBody
                || (sourceOffset == region.HandlerAddress) != (targetOffset == region.HandlerAddress)
                || IsBetween(region.BodyStartAddress, sourceOffset, targetOffset)
                || IsBetween(region.BodyEndAddress, sourceOffset, targetOffset)
                || IsBetween(region.HandlerAddress, sourceOffset, targetOffset))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBetween(int boundary, int firstOffset, int secondOffset)
    {
        return boundary > Math.Min(firstOffset, secondOffset)
            && boundary < Math.Max(firstOffset, secondOffset);
    }
}