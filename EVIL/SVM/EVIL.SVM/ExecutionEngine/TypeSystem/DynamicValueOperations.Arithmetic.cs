namespace EVIL.SVM.ExecutionEngine.TypeSystem;

using System;
using EVIL.VM.VIK.TypeSystem;

public static partial class DynamicValueOperations
{
    public static DynamicValue Add(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number && b.Type == DynamicValueType.Number)
        {
            return new(a.Number + b.Number);
        }

        if (a.Type == DynamicValueType.String && b.Type == DynamicValueType.String)
        {
            return new(a.String + b.String);
        }

        if (a.Type == DynamicValueType.String)
        {
            return new(a.String + b.ConvertToString(bOrigin).String);
        }

        if (b.Type == DynamicValueType.String)
        {
            return new(a.ConvertToString(aOrigin).String + b.String);
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to add a {Describe(a, aOrigin)} to a {Describe(b, bOrigin)}."
        );
    }

    public static DynamicValue Subtract(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number && b.Type == DynamicValueType.Number)
        {
            return new(a.Number - b.Number);
        }
            
        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to subtract a {Describe(b, bOrigin)} from a {Describe(a, aOrigin)}."
        );
    }

    public static DynamicValue Multiply(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number && b.Type == DynamicValueType.Number)
        {
            return new(a.Number * b.Number);
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to multiply a {Describe(a, aOrigin)} by a {Describe(b, bOrigin)}."
        );
    }

    public static DynamicValue DivideBy(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number || b.Type == DynamicValueType.Number)
        {
            if (b.Number == 0)
            {
                throw new DivisionByZeroException(
                    aOrigin == null && bOrigin == null
                        ? null
                        : $"Attempt to divide by zero (numerator: {Describe(a, aOrigin)}, denominator: {Describe(b, bOrigin)})."
                );
            }

            return new(a.Number / b.Number);
        }
            
        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to divide a {Describe(a, aOrigin)} by a {Describe(b, bOrigin)}."
        );
    }
        
    public static DynamicValue Modulo(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.Number || b.Type == DynamicValueType.Number)
        {
            if (b.Number == 0)
            {
                throw new DivisionByZeroException(
                    aOrigin == null && bOrigin == null
                        ? null
                        : $"Attempt to divide by zero (dividend: {Describe(a, aOrigin)}, divisor: {Describe(b, bOrigin)})."
                );
            }

            return new(a.Number - b.Number * Math.Floor(a.Number / b.Number));
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to perform a modulo operation using a {Describe(a, aOrigin)} and a {Describe(b, bOrigin)}."
        );
    }

    public static DynamicValue ArithmeticallyNegate(
        this DynamicValue a,
        string? origin = null)
    {
        if (a.Type == DynamicValueType.Number)
        {
            return new(-a.Number);
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to arithmetically negate a {Describe(a, origin)}."
        );
    }

    public static DynamicValue Increment(
        this DynamicValue a,
        string? origin = null)
    {
        if (a.Type == DynamicValueType.Number)
        {
            return new(a.Number + 1);
        }
            
        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to increment a {Describe(a, origin)}."
        );
    }

    public static DynamicValue Decrement(
        this DynamicValue a,
        string? origin = null)
    {
        if (a.Type == DynamicValueType.Number)
        {
            return new(a.Number - 1);
        }
            
        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to decrement a {Describe(a, origin)}."
        );
    }

    private static string Describe(DynamicValue value, string? origin)
        => origin == null 
         ? value.Type.ToString()
         : $"{value.Type} ({origin})";
}