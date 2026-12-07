namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.TranslationEngine.Optimization;

internal sealed class ConditionalJumpFoldingOptimizer : IBytecodeOptimizer
{
    public void Optimize(BytecodeOptimizationContext context)
    {
        var instructions = context.Instructions;
        for (var i = 0; i < instructions.Count - 2; i++)
        {
            var branch = instructions[i];
            var jump = instructions[i + 1];
            var fallthrough = instructions[i + 2];
            if (branch.OpCode is not (OpCode.FJMP or OpCode.TJMP)
                || jump.OpCode != OpCode.JUMP
                || jump.IsJumpTarget
                || branch.TargetOffset != fallthrough.Offset
                || jump.TargetOffset is not { } targetOffset
                || IntersectsProtectedRegionBoundary(
                    context,
                    branch.Offset,
                    jump.Offset + jump.Length
                ))
            {
                continue;
            }

            context.ReplaceInstructions(
                i,
                2,
                BytecodeInstructionEncoder.EncodeJump(
                    context.Chunk,
                    branch.OpCode == OpCode.FJMP ? OpCode.TJMP : OpCode.FJMP,
                    targetOffset
                )
            );
            i++;
        }
    }

    private static bool IntersectsProtectedRegionBoundary(
        BytecodeOptimizationContext context,
        int startOffset,
        int endOffset)
        => context.Chunk.ProtectedRegions.Any(region =>
            IsWithinRewrite(region.BodyStartAddress, startOffset, endOffset)
            || IsWithinRewrite(region.BodyEndAddress, startOffset, endOffset)
            || IsWithinRewrite(region.HandlerAddress, startOffset, endOffset)
        );

    private static bool IsWithinRewrite(int offset, int startOffset, int endOffset)
        => offset >= startOffset && offset <= endOffset;
}