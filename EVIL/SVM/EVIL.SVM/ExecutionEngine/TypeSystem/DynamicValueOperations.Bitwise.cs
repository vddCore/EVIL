namespace EVIL.SVM.ExecutionEngine.TypeSystem;

using EVIL.VM.VIK.TypeSystem;

public static partial class DynamicValueOperations
{
    public static DynamicValue BitwiseNegate(
        this DynamicValue a,
        string? origin = null)
    {
        if (a.Type == DynamicValueType.Number)
        {
            return new(~(long)a.Number);
        }
            
        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to bitwise-not a {Describe(a, origin)}."
        );
    }
        
    public static DynamicValue BitwiseAnd(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number && b.Type == DynamicValueType.Number)
        {
            return new((long)a.Number & (long)b.Number);
        }

        if (a.Type == DynamicValueType.Boolean && b.Type == DynamicValueType.Boolean)
        {
            return new(a.Boolean & b.Boolean);
        }
            
        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to bitwise-and a {Describe(a, aOrigin)} and a {Describe(b, bOrigin)}."
        );
    }

    public static DynamicValue BitwiseOr(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number && b.Type == DynamicValueType.Number)
        {
            return new((long)a.Number | (long)b.Number);
        }
            
        if (a.Type == DynamicValueType.Boolean && b.Type == DynamicValueType.Boolean)
        {
            return new(a.Boolean | b.Boolean);
        }
            
        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to bitwise-or a {Describe(a, aOrigin)} and a {Describe(b, bOrigin)}."
        );
    }
        
    public static DynamicValue BitwiseXor(
        this DynamicValue a,
        DynamicValue b, 
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number && b.Type == DynamicValueType.Number)
        {
            return new((long)a.Number ^ (long)b.Number);
        }
            
        if (a.Type == DynamicValueType.Boolean && b.Type == DynamicValueType.Boolean)
        {
            return new(a.Boolean ^ b.Boolean);
        }
            
        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to bitwise-xor a {Describe(a, aOrigin)} and a {Describe(b, bOrigin)}."
        );
    }
}