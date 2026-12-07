namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.TranslationEngine.Optimization;

internal sealed class RedundantStackOptimizer : IBytecodeOptimizer
{
    public void Optimize(BytecodeOptimizationContext context)
    {
        var instructions = context.Instructions;
        for (var i = 0; i < instructions.Count - 1; i++)
        {
            if (instructions[i].OpCode != OpCode.DUP
                || instructions[i + 1].OpCode != OpCode.POP
                || instructions[i].IsJumpTarget
                || instructions[i + 1].IsJumpTarget)
            {
                continue;
            }

            context.RemoveInstructions(i, 2);
            i++;
        }
    }
}