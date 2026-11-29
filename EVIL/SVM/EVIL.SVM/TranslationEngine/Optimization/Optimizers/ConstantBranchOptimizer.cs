namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.VM.VIK.TypeSystem;

internal sealed class ConstantBranchOptimizer : IBytecodeOptimizer
{
    public void Optimize(BytecodeOptimizationContext context)
    {
        var instructions = context.Instructions;
        
        for (var i = 0; i < instructions.Count - 1; i++)
        {
            var branch = instructions[i + 1];
            
            if (branch.IsJumpTarget
                || branch.TargetOffset is not { } targetOffset
                || !BytecodeConstantUtilities.TryReadConstant(context.Chunk, instructions[i], out var value))
            {
                continue;
            }

            var branchTaken = branch.OpCode switch
            {
                OpCode.FJMP => !DynamicValue.IsTruth(value),
                OpCode.TJMP => DynamicValue.IsTruth(value),
                OpCode.NJMP => value == DynamicValue.Nil,
                OpCode.VJMP => value != DynamicValue.Nil,
                _ => (bool?)null
            };

            if (!branchTaken.HasValue)
            {
                continue;
            }

            context.ReplaceInstructions(
                i,
                2,
                branchTaken.Value
                    ? BytecodeInstructionEncoder.EncodeJump(context.Chunk, targetOffset)
                    : []
            );
            
            i++;
        }
    }
}