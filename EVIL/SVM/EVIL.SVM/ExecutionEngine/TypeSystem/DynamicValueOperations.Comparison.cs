namespace EVIL.SVM.ExecutionEngine.TypeSystem;

using EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;
using EVIL.VM.VIK.TypeSystem;
using static VM.VIK.TypeSystem.DynamicValue;

public static partial class DynamicValueOperations
{
    public static DynamicValue IsDeeplyEqualTo(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Table && b.Type == DynamicValueType.Table)
        {
            return new(a.Table!.IsDeeplyEqualTo(b.Table!));
        }

        if (a.Type == DynamicValueType.Array && b.Type == DynamicValueType.Array)
        {
            return new(a.Array!.IsDeeplyEqualTo(b.Array!));
        }

        if (a.Type == DynamicValueType.Error && b.Type == DynamicValueType.Error)
        {
            return new(
                a.GetExtensionValue<Error>()!.IsDeeplyEqualTo(
                    b.GetExtensionValue<Error>()!
                )
            );
        }

        try
        {
            return a.IsEqualTo(
                b,
                aOrigin,
                bOrigin
            );
        }
        catch (UnsupportedDynamicValueOperationException)
        {
            throw new UnsupportedDynamicValueOperationException(
                $"Attempt to deeply compare (<==>) a {Describe(a, aOrigin)} with a {Describe(b, bOrigin)}."
            );
        }
    }

    public static DynamicValue IsDeeplyNotEqualTo(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Table 
            && b.Type == DynamicValueType.Table)
        {
            return new(!a.Table!.IsDeeplyEqualTo(b.Table!));
        }
            
        if (a.Type == DynamicValueType.Array 
            && b.Type == DynamicValueType.Array)
        {
            return new(!a.Array!.IsDeeplyEqualTo(b.Array!));
        }
            
        if (a.Type == DynamicValueType.Error 
            && b.Type == DynamicValueType.Error)
        {
            return new(
                !a.GetExtensionValue<Error>()!
                  .IsDeeplyEqualTo(
                  b.GetExtensionValue<Error>()!
                )
            );
        }

        try
        {
            return IsNotEqualTo(a, b, aOrigin, bOrigin);
        }
        catch (UnsupportedDynamicValueOperationException)
        {
            throw new UnsupportedDynamicValueOperationException(
                $"Attempt to deeply compare (<!=>) a {Describe(a, aOrigin)} with a {Describe(b, bOrigin)}."
            );
        }
    }

    public static DynamicValue IsEqualTo(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type != b.Type)
            return False;

        switch (a.Type)
        {
            case DynamicValueType.Nil:
                return b.Type == DynamicValueType.Nil;

            case DynamicValueType.Number:
                return a.Number.Equals(b.Number);

            case DynamicValueType.String:
                return a.String == b.String;

            case DynamicValueType.Boolean:
                return a.Boolean == b.Boolean;

            case DynamicValueType.Table:
                return a.Table == b.Table;

            case DynamicValueType.Fiber:
            case DynamicValueType.Chunk:
            case DynamicValueType.Error:
            case DynamicValueType.NativeFunction:
                return a.Extension!.IsEqualTo(b.Extension!);
                
            case DynamicValueType.TypeCode:
                return a.TypeCode == b.TypeCode;
                
            case DynamicValueType.NativeObject:
                return a.NativeObject == b.NativeObject;
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to compare (==) a {Describe(a, aOrigin)} with a {Describe(b, bOrigin)}."
        );
    }

    public static DynamicValue IsNotEqualTo(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type != b.Type)
            return True;

        switch (a.Type)
        {
            case DynamicValueType.Nil:
                return b.Type != DynamicValueType.Nil;

            case DynamicValueType.Number:
                return !a.Number.Equals(b.Number);

            case DynamicValueType.String:
                return a.String != b.String;

            case DynamicValueType.Boolean:
                return a.Boolean != b.Boolean;

            case DynamicValueType.Table:
                return a.Table != b.Table;

            case DynamicValueType.Fiber:
            case DynamicValueType.Chunk:
            case DynamicValueType.Error:
            case DynamicValueType.NativeFunction:
                return !a.Extension!.IsEqualTo(b.Extension!);
                
            case DynamicValueType.TypeCode:
                return a.TypeCode != b.TypeCode;
                
            case DynamicValueType.NativeObject:
                return a.NativeObject != b.NativeObject;
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to compare (!=) a {Describe(a, aOrigin)} with a {Describe(b, bOrigin)}."
        );
    }

    public static DynamicValue IsGreaterThan(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number 
            && b.Type == DynamicValueType.Number)
        {
            return new(a.Number > b.Number);
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to compare (>) a {Describe(a, aOrigin)} with a {Describe(b, bOrigin)}."
        );
    }

    public static DynamicValue IsLessThan(
        this DynamicValue a,
        DynamicValue b, 
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number 
            && b.Type == DynamicValueType.Number)
        {
            return new(a.Number < b.Number);
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to compare (<) a {Describe(a, aOrigin)} with a {Describe(b, bOrigin)}."
        );
    }

    public static DynamicValue IsGreaterThanOrEqualTo(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number 
            && b.Type == DynamicValueType.Number)
        {
            return new(a.Number >= b.Number);
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to compare (>=) a {Describe(a, aOrigin)} with a {Describe(b, bOrigin)}."
        );
    }

    public static DynamicValue IsLessThanOrEqualTo(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number 
            && b.Type == DynamicValueType.Number)
        {
            return new(a.Number <= b.Number);
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to compare (<=) a {Describe(a, aOrigin)} with a {Describe(b, bOrigin)}."
        );
    }
}