namespace EVIL.SVM.TranslationEngine.Optimization;

using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;
using EVIL.VM.VIK.TypeSystem;

internal static class BytecodeConstantUtilities
{
    public static bool TryReadConstant(Chunk chunk, Instruction instruction, out DynamicValue value)
    {
        switch (instruction.OpCode)
        {
            case OpCode.LDNIL:
                value = DynamicValue.Nil;
                return true;

            case OpCode.LDZERO:
                value = DynamicValue.Zero;
                return true;

            case OpCode.LDONE:
                value = DynamicValue.One;
                return true;

            case OpCode.LDTRUE:
                value = DynamicValue.True;
                return true;

            case OpCode.LDFALSE:
                value = DynamicValue.False;
                return true;

            case OpCode.LDNUM:
                value = new DynamicValue((double)instruction.Operands[0].RawValue);
                return true;

            case OpCode.LDNUM_I8:
                value = new DynamicValue((sbyte)instruction.RawBytes.Span[1]);
                return true;

            case OpCode.LDSTR:
            {
                var stringId = (int)instruction.Operands[0].RawValue;
                var constant = chunk.StringPool[stringId];
                
                if (constant == null)
                {
                    value = DynamicValue.Nil;
                    return false;
                }

                value = new DynamicValue(constant);
                return true;
            }

            case OpCode.LDTYPE:
                value = new DynamicValue((DynamicValueType)(byte)instruction.Operands[0].RawValue);
                return true;

            default:
                value = DynamicValue.Nil;
                return false;
        }
    }

    public static bool IsPrimitive(DynamicValue value)
        => value.Type is DynamicValueType.Nil
            or DynamicValueType.Number
            or DynamicValueType.Boolean
            or DynamicValueType.String
            or DynamicValueType.TypeCode;
}