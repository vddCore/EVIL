namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using EVIL.SVM.ExecutionEngine.Diagnostics;

internal sealed class PeepholeOptimizer : IBytecodeOptimizer
{
    public void Optimize(BytecodeOptimizationContext context)
    {
        var instructions = context.Instructions;
        for (var i = 0; i < instructions.Count; i++)
        {
            var instruction = instructions[i];
            if (instruction.OpCode == OpCode.JUMP
                && instruction.TargetOffset == instruction.Offset + instruction.Length)
            {
                context.RemoveInstructions(i, 1);
                continue;
            }

            if (i + 1 < instructions.Count
                && instructions[i + 1].OpCode == OpCode.POP
                && !instruction.IsJumpTarget
                && !instructions[i + 1].IsJumpTarget
                && BytecodeConstantUtilities.TryReadConstant(context.Chunk, instruction, out _))
            {
                context.RemoveInstructions(i, 2);
                i++;
            }
        }
    }
}