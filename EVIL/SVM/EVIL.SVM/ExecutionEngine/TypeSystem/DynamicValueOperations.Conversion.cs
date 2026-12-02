namespace EVIL.SVM.ExecutionEngine.TypeSystem;

using System;
using System.Globalization;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;
using EVIL.VM.VIK.TypeSystem;

public static partial class DynamicValueOperations
{
    public static DynamicValue ConvertToString(
        this DynamicValue a,
        string? origin = null)
    {
        switch (a.Type)
        {
            case DynamicValueType.Nil:
                return "nil";
            
            case DynamicValueType.Number:
                return a.Number.ToString(CultureInfo.InvariantCulture);
            
            case DynamicValueType.String:
                return a.String!;
            
            case DynamicValueType.Boolean:
                return a.Boolean.ToString().ToLowerInvariant();
            
            case DynamicValueType.Table:
                return $"Table {a.Table!.Length}";
            
            case DynamicValueType.Array:
                return $"Array {a.Array!.Length}";
            
            case DynamicValueType.Fiber:
            {
                unsafe
                {
                    var fib = a.GetExtensionValue<Fiber>()!;
                    var reference = __makeref(fib);

                    #pragma warning disable 8500
                    return $"Fiber {**(IntPtr**)&reference}";
                    #pragma warning restore 8500
                }
            }
            case DynamicValueType.Chunk:
            {
                var chunk = a.GetExtensionValue<Chunk>()!;
                return $"Function {chunk.Name}({chunk.ParameterCount})";
            }
            
            case DynamicValueType.Error:
            {
                var error = a.GetExtensionValue<Error>()!;
                if (error["msg"].Type == DynamicValueType.String)
                {
                    return $"Error[{error["msg"].String}]";
                }
                else
                {
                    return $"Error[{error.Length}]";
                }
            }

            case DynamicValueType.TypeCode:
            {
                return a.TypeCode switch
                {
                    DynamicValueType.Chunk => "Function",
                    DynamicValueType.TypeCode => "Type",
                    _ => a.TypeCode.ToString()
                };
            }
            
            case DynamicValueType.NativeFunction:
            {
                var nativeFunction = a.GetExtensionValue<NativeFunctionDelegate>()!;
                return $"NativeFunction {nativeFunction.Method.DeclaringType!.FullName}::{nativeFunction.Method.Name}";
            }
            
            case DynamicValueType.NativeObject:
            {
                if (a.NativeObject == null)
                {
                    return "NativeObject null";
                }

                var typeName = a.NativeObject.GetType().FullName;
                return $"NativeObject {typeName} ({a.NativeObject})";
            }
            
            default:
            {
                throw new UnsupportedDynamicValueOperationException(
                    $"Attempt to convert a {Describe(a, origin)} to String."
                );
            }
        }
    }

    public static DynamicValue ConvertToNumber(
        this DynamicValue a,
        string? origin = null)
    {
        switch (a.Type)
        {
            case DynamicValueType.String:
            {
                try
                {
                    return double.Parse(a.String!);
                }
                catch (FormatException)
                {
                    return DynamicValue.Nil;
                }
                catch (OverflowException)
                {
                    return DynamicValue.Nil;
                }
                catch (Exception e)
                {
                    throw new MalformedNumberException(
                        $"Attempt to convert '{a.String}'{(origin == null ? string.Empty : $" ({origin})")} to a Number.",
                        e
                    );
                }
            }

            case DynamicValueType.Boolean:
                return a.Boolean ? 1 : 0;

            case DynamicValueType.TypeCode:
                return (int)a.TypeCode;
                
            case DynamicValueType.Number:
                return a.Number;
                
            default:
            {
                throw new UnsupportedDynamicValueOperationException(
                    $"Attempt to convert a {Describe(a, origin)} to Number."
                );
            }
        }
    }
}