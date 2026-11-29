namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.TypeSystem;
using EVIL.VM.VIK.TypeSystem;

internal sealed class ShortCircuitConstantOptimizer : IBytecodeOptimizer
{
    public void Optimize(BytecodeOptimizationContext context)
    {
        var instructions = context.Instructions;
        var indexByOffset = instructions
            .Select((instruction, index) => (instruction.Offset, index))
            .ToDictionary(item => item.Offset, item => item.index);

        for (var index = 0; index + 13 < instructions.Count; index++)
        {
            var opCode = instructions[index + 7].OpCode;
            if (instructions[index + 1].OpCode != OpCode.DUP
                || instructions[index + 2].OpCode != OpCode.TYPE
                || instructions[index + 3].OpCode != OpCode.LDTYPE
                || (byte)instructions[index + 3].Operands[0].RawValue != (byte)DynamicValueType.Table
                || instructions[index + 4].OpCode != OpCode.CEQ
                || instructions[index + 5].OpCode != OpCode.TJMP
                || instructions[index + 6].OpCode != OpCode.DUP
                || opCode is not (OpCode.FJMP or OpCode.TJMP)
                || instructions[index + 8].OpCode is not (
                    OpCode.LDNIL or OpCode.LDZERO or OpCode.LDONE or OpCode.LDTRUE or OpCode.LDFALSE
                    or OpCode.LDNUM or OpCode.LDNUM_I8 or OpCode.LDSTR or OpCode.LDTYPE
                )
                || instructions[index + 9].OpCode != (opCode == OpCode.FJMP ? OpCode.LAND : OpCode.LOR)
                || instructions[index + 10].OpCode != OpCode.JUMP
                || instructions[index + 11].OpCode != OpCode.POP
                || instructions[index + 12].OpCode != (opCode == OpCode.FJMP ? OpCode.LDFALSE : OpCode.LDTRUE)
                || instructions[index + 5].TargetOffset != instructions[index + 8].Offset
                || instructions[index + 7].TargetOffset != instructions[index + 11].Offset
                || instructions[index + 10].TargetOffset is not { } endOffset
                || !indexByOffset.TryGetValue(endOffset, out var endIndex)
                || endIndex != index + 13
                || instructions.Skip(index + 1).Take(12).Where((_, offset) => offset != 7 && offset != 10)
                    .Any(instruction => instruction.IsJumpTarget
                        && instruction.Offset != instructions[index + 8].Offset
                        && instruction.Offset != instructions[index + 11].Offset)
                || !BytecodeConstantUtilities.TryReadConstant(context.Chunk, instructions[index], out var left)
                || !BytecodeConstantUtilities.TryReadConstant(context.Chunk, instructions[index + 8], out var right)
                || !BytecodeConstantUtilities.IsPrimitive(left)
                || !BytecodeConstantUtilities.IsPrimitive(right)
                || left.Type == DynamicValueType.TypeCode && left.TypeCode == DynamicValueType.Table)
            {
                continue;
            }

            var result = opCode == OpCode.FJMP
                ? left.LogicalAnd(right)
                : left.LogicalOr(right);
            context.ReplaceInstructions(
                index,
                13,
                BytecodeInstructionEncoder.EncodeConstant(context.Chunk, result)
            );
            index += 12;
        }
    }
}