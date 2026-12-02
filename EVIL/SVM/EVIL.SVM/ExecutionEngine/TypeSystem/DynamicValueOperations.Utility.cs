namespace EVIL.SVM.ExecutionEngine.TypeSystem;

using System;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;
using EVIL.VM.VIK;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;
using Array = EVIL.VM.VIK.Collections.Array;

public static partial class DynamicValueOperations
{
    private const double LongRangeUpperExclusive = 9223372036854775808d;
    private const double LongRangeLowerInclusive = -9223372036854775808d;
    
    public static DynamicValue Contains(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (a.Type == DynamicValueType.String)
        {
            if (b.Type == DynamicValueType.String)
            {
                return new(a.String!.Contains(b.String!, StringComparison.InvariantCulture));
            }
        }

        if (a.Type == DynamicValueType.Table)
        {
            if (b.Type == DynamicValueType.String || b.Type == DynamicValueType.Number)
            {
                return new(a.Table!.Contains(b));
            }
        }

        if (a.Type == DynamicValueType.Array)
        {
            return new(a.Array!.IndexOf(b) >= 0);
        }

        if (a.Type == DynamicValueType.Error)
        {
            return new(a.GetExtensionValue<Error>()!.Contains(b));
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to check if a {Describe(a, aOrigin)} contains a {Describe(b, bOrigin)}."
        );
    }

    public static DynamicValue GetLength(
        this DynamicValue a,
        string? origin = null)
    {
        if (a.Type == DynamicValueType.String)
        {
            return new(a.String!.Length);
        }

        if (a.Type == DynamicValueType.Array)
        {
            return new(a.Array!.Length);
        }

        if (a.Type == DynamicValueType.Table)
        {
            return new(a.Table!.Length);
        }

        if (a.Type == DynamicValueType.Error)
        {
            return new(a.GetExtensionValue<Error>()!.Length);
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to get length of a {Describe(a, origin)}."
        );
    }

    public static DynamicValue Index(
        this DynamicValue a,
        DynamicValue key,
        string? aOrigin = null,
        string? keyOrigin = null)
    {
        switch (a.Type)
        {
            case DynamicValueType.Table:
                return a.Table![key];
                
            case DynamicValueType.NativeObject when a.NativeObject is IIndexableObject indexable:
                return indexable.Index(key);

            case DynamicValueType.Array when key.Type != DynamicValueType.Number:
                throw new UnsupportedDynamicValueOperationException(
                    $"Attempt to index an {Describe(a, aOrigin)} using a {Describe(key, keyOrigin)}."
                );

            case DynamicValueType.Array:
                try
                {
                    return a.Array![(int)key.Number];
                }
                catch (ArrayException exception) when (aOrigin != null || keyOrigin != null)
                {
                    throw new ArrayException(
                        $"{exception.Message} (target {Describe(a, aOrigin)}, index {Describe(key, keyOrigin)}).",
                        exception
                    );
                }

            case DynamicValueType.String when key.Type != DynamicValueType.Number:
                throw new UnsupportedDynamicValueOperationException(
                    $"Attempt to index a {Describe(a, aOrigin)} using a {Describe(key, keyOrigin)}."
                );

            case DynamicValueType.String when key.Number % 1 != 0:
                throw new UnsupportedDynamicValueOperationException(
                    $"Attempt to index a {Describe(a, aOrigin)} using a fractional number{FormatOrigin(keyOrigin)}."
                );

            case DynamicValueType.String when key.Number < 0 || key.Number >= a.String!.Length:
                return DynamicValue.Nil;

            case DynamicValueType.String:
                return new(a.String![(int)key.Number]);

            case DynamicValueType.Chunk when key.Type != DynamicValueType.String:
                throw new UnsupportedDynamicValueOperationException(
                    keyOrigin == null
                        ? "Chunks may only be indexed using a String."
                        : $"Chunks may only be indexed using a String, not a {Describe(key, keyOrigin)}."
                );

            case DynamicValueType.Chunk:
            {
                var chunk = a.GetExtensionValue<Chunk>()![key.String!];
                return chunk == null ? DynamicValue.Nil : DynamicValue.FromExtension(chunk);
            }

            case DynamicValueType.Error:
                return a.GetExtensionValue<Error>()![key];
                
            default:
                throw new UnsupportedDynamicValueOperationException(
                    $"Attempt to index a non-indexable {Describe(a, aOrigin)} value" +
                    (keyOrigin == null ? "." : $" using a {Describe(key, keyOrigin)}.")
                );
        }
    }

    internal static DynamicValue Slice(
        this DynamicValue value,
        DynamicValue? startValue,
        DynamicValue? endValue,
        SliceFlags flags,
        string? valueOrigin = null,
        string? startOrigin = null,
        string? endOrigin = null)
    {
        const SliceFlags knownFlags = SliceFlags.StartPresent
                                      | SliceFlags.EndPresent
                                      | SliceFlags.StartFromEnd
                                      | SliceFlags.EndFromEnd
                                      | SliceFlags.ScalarResult;

        if ((flags & ~knownFlags) != 0
            || (flags.HasFlag(SliceFlags.StartFromEnd) && !flags.HasFlag(SliceFlags.StartPresent))
            || (flags.HasFlag(SliceFlags.EndFromEnd) && !flags.HasFlag(SliceFlags.EndPresent))
            || (flags.HasFlag(SliceFlags.StartPresent) != startValue.HasValue)
            || (flags.HasFlag(SliceFlags.EndPresent) != endValue.HasValue))
        {
            throw new UnsupportedDynamicValueOperationException(
                "Invalid SLICE instruction flags."
            );
        }

        if (value.Type is not (DynamicValueType.Array or DynamicValueType.String))
        {
            throw new UnsupportedDynamicValueOperationException(
                $"Attempt to slice a non-sliceable {Describe(value, valueOrigin)} value."
            );
        }

        var length = value.Type == DynamicValueType.Array
            ? value.Array!.Length
            : value.String!.Length;
        
        var isScalar = flags.HasFlag(SliceFlags.ScalarResult);

        if (isScalar && (!flags.HasFlag(SliceFlags.StartPresent) || flags.HasFlag(SliceFlags.EndPresent)))
        {
            throw new UnsupportedDynamicValueOperationException(
                "Invalid scalar SLICE instruction flags."
            );
        }

        var start = flags.HasFlag(SliceFlags.StartPresent)
            ? ResolveSliceBound(startValue!.Value, flags.HasFlag(SliceFlags.StartFromEnd), length, startOrigin)
            : 0L;
        
        var end = flags.HasFlag(SliceFlags.EndPresent)
            ? ResolveSliceBound(endValue!.Value, flags.HasFlag(SliceFlags.EndFromEnd), length, endOrigin)
            : length;

        if (isScalar)
        {
            if (start < 0 || start >= length)
            {
                throw new UnsupportedDynamicValueOperationException(
                    $"Index {start} was out of bounds for a collection of length {length}" +
                    (valueOrigin == null && startOrigin == null
                        ? "."
                        : $" (collection {Describe(value, valueOrigin)}, index {Describe(startValue!.Value, startOrigin)}).")
                );
            }

            return value.Type == DynamicValueType.Array
                ? value.Array![(int)start]
                : new DynamicValue(value.String![(int)start]);
        }

        if (start < 0 || end < 0 || start > end || end > length)
        {
            throw new UnsupportedDynamicValueOperationException(
                $"Slice bounds [{start}..{end}] are invalid for a collection of length {length}" +
                (valueOrigin == null && startOrigin == null && endOrigin == null
                    ? "."
                    : $" (collection {Describe(value, valueOrigin)}, start {FormatSliceBound(startValue, startOrigin)}, end {FormatSliceBound(endValue, endOrigin)}).")
            );
        }

        var sliceLength = (int)(end - start);
        if (value.Type == DynamicValueType.String)
        {
            return new DynamicValue(value.String!.Substring((int)start, sliceLength));
        }

        var items = new DynamicValue[sliceLength];
        for (var i = 0; i < sliceLength; i++)
        {
            items[i] = value.Array![(int)start + i];
        }

        return new DynamicValue(new Array(items));
    }

    private static long ResolveSliceBound(
        DynamicValue value,
        bool fromEnd, 
        int length,
        string? origin)
    {
        if (value.Type != DynamicValueType.Number)
        {
            throw new UnsupportedDynamicValueOperationException(
                $"A slice bound must be a Number, not a {Describe(value, origin)}."
            );
        }

        var number = value.Number;
        if (!double.IsFinite(number))
        {
            throw new UnsupportedDynamicValueOperationException(
                $"Slice bounds must be finite numbers{FormatOrigin(origin)}."
            );
        }

        if (number % 1 != 0)
        {
            throw new UnsupportedDynamicValueOperationException(
                $"Slice bounds must be integral numbers{FormatOrigin(origin)}."
            );
        }
        
        if (number < LongRangeLowerInclusive || number >= LongRangeUpperExclusive)
        {
            throw new UnsupportedDynamicValueOperationException(
                $"Slice bound is outside the range of representable indices{FormatOrigin(origin)}."
            );
        }

        var bound = (long)number;
        if (!fromEnd)
        {
            return bound;
        }

        try
        {
            return checked(length + bound);
        }
        catch (OverflowException)
        {
            throw new UnsupportedDynamicValueOperationException(
                $"Resolved from-end slice bound is outside the range of representable indices{FormatOrigin(origin)}."
            );
        }
    }

    private static string FormatSliceBound(DynamicValue? value, string? origin)
        => value.HasValue ? Describe(value.Value, origin) : "<omitted>";

    private static string FormatOrigin(string? origin)
        => origin == null ? string.Empty : $" ({origin})";

    public static DynamicValue ShiftLeft(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (b.Type != DynamicValueType.Number)
        {
            throw new UnsupportedDynamicValueOperationException(
                $"Attempt to left-shift a {Describe(a, aOrigin)} by a {Describe(b, bOrigin)}."
            );
        }

        if (a.Type == DynamicValueType.Number)
        {
            return new((long)a.Number << (int)b.Number);
        }

        if (a.Type == DynamicValueType.String)
        {
            var amount = (int)b.Number;
            var str = a.String!;

            if (amount >= str.Length)
            {
                return DynamicValue.EmptyString;
            }

            return new(str[amount..]);
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to left-shift a {Describe(a, aOrigin)}."
        );
    }

    public static DynamicValue ShiftRight(
        this DynamicValue a,
        DynamicValue b,
        string? aOrigin = null,
        string? bOrigin = null)
    {
        if (b.Type != DynamicValueType.Number)
        {
            throw new UnsupportedDynamicValueOperationException(
                $"Attempt to right-shift a {Describe(a, aOrigin)} by a {Describe(b, bOrigin)}."
            );
        }

        if (a.Type == DynamicValueType.Number)
        {
            return new((long)a.Number >> (int)b.Number);
        }

        if (a.Type == DynamicValueType.String)
        {
            var str = a.String!;
            var amount = str.Length - (int)b.Number;

            if (amount <= 0)
            {
                return DynamicValue.EmptyString;
            }

            return new(str.Substring(0, amount));
        }

        throw new UnsupportedDynamicValueOperationException(
            $"Attempt to right-shift a {Describe(a, aOrigin)}."
        );
    }
}