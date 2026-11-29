namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using System.Collections.Generic;
using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;

internal sealed class SafeNavigationChainOptimizer : IBytecodeOptimizer
{
    private readonly record struct NullCheck(int JumpInstructionIndex, int EndOffset);

    public void Optimize(BytecodeOptimizationContext context)
    {
        var instructions = context.Instructions;
        var indexByOffset = instructions
            .Select((instruction, index) => (instruction.Offset, index))
            .ToDictionary(item => item.Offset, item => item.index);

        for (var index = 0; index < instructions.Count; index++)
        {
            if (!TryGetNullCheck(instructions, index, out var nullCheck))
            {
                continue;
            }

            var targetOffset = nullCheck.EndOffset;
            var visitedTargets = new HashSet<int>();
            while (visitedTargets.Add(targetOffset)
                   && indexByOffset.TryGetValue(targetOffset, out var nextCheckIndex)
                   && TryGetNullCheck(instructions, nextCheckIndex, out var nextCheck))
            {
                targetOffset = nextCheck.EndOffset;
            }

            var jumpInstruction = instructions[nullCheck.JumpInstructionIndex];
            if (jumpInstruction.IsJumpTarget || targetOffset == nullCheck.EndOffset)
            {
                continue;
            }

            context.ReplaceInstructions(
                nullCheck.JumpInstructionIndex,
                1,
                BytecodeInstructionEncoder.EncodeJump(context.Chunk, targetOffset)
            );
        }
    }

    private static bool TryGetNullCheck(
        IReadOnlyList<Instruction> instructions,
        int startIndex,
        out NullCheck nullCheck)
    {
        if (startIndex + 3 < instructions.Count
            && instructions[startIndex].OpCode == OpCode.DUP
            && instructions[startIndex + 1].OpCode == OpCode.VJMP
            && instructions[startIndex + 1].TargetOffset == instructions[startIndex + 3].Offset
            && instructions[startIndex + 2].OpCode == OpCode.JUMP
            && instructions[startIndex + 2].TargetOffset is { } endOffset)
        {
            nullCheck = new NullCheck(startIndex + 2, endOffset);
            return true;
        }

        nullCheck = default;
        return false;
    }
}