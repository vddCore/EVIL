namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.TranslationEngine.Optimization;

internal sealed class NegatedBranchOptimizer : IBytecodeOptimizer
{
    public void Optimize(BytecodeOptimizationContext context)
    {
        var instructions = context.Instructions;
        for (var i = 0; i < instructions.Count - 1; i++)
        {
            var branch = instructions[i + 1];
            if (instructions[i].OpCode != OpCode.LNOT
                || branch.OpCode is not (OpCode.FJMP or OpCode.TJMP)
                || branch.IsJumpTarget
                || branch.TargetOffset is not { } targetOffset
                || IsProtectedRegionBoundary(context, branch.Offset))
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

    private static bool IsProtectedRegionBoundary(BytecodeOptimizationContext context, int offset)
        => context.Chunk.ProtectedRegions.Any(region =>
            region.BodyStartAddress == offset
            || region.BodyEndAddress == offset
            || region.HandlerAddress == offset
        );
}