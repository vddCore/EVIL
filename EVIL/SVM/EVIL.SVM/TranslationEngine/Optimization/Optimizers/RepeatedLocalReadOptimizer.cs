namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;
using EVIL.SVM.TranslationEngine.Optimization;

internal sealed class RepeatedLocalReadOptimizer : IBytecodeOptimizer
{
    public void Optimize(BytecodeOptimizationContext context)
    {
        var instructions = context.Instructions;
        for (var i = 0; i < instructions.Count - 1; i++)
        {
            var first = instructions[i];
            var second = instructions[i + 1];
            if (second.IsJumpTarget
                || !TryGetLocalSlot(first, out var firstSlot)
                || !TryGetLocalSlot(second, out var secondSlot)
                || firstSlot != secondSlot)
            {
                continue;
            }

            context.ReplaceInstructions(
                i + 1,
                1,
                new byte[] { (byte)OpCode.DUP }
            );
        }
    }

    private static bool TryGetLocalSlot(Instruction instruction, out int slot)
    {
        if (instruction.OpCode is not (OpCode.GETLOCAL
            or OpCode.GETLOCAL_B
            or OpCode.GETLOCAL_0
            or OpCode.GETLOCAL_1
            or OpCode.GETLOCAL_2
            or OpCode.GETLOCAL_3))
        {
            slot = -1;
            return false;
        }

        slot = (int)instruction.Operands[0].RawValue;
        return true;
    }
}