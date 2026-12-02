namespace EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;

using System.Runtime.CompilerServices;
using EVIL.VM.VIK.TypeSystem;

public sealed class NativeFunction(NativeFunctionDelegate function) 
    : IDynamicValueExtension
{
    public NativeFunctionDelegate Function { get; } = function;

    public DynamicValueType ValueType => DynamicValueType.NativeFunction;
    public string ExtensionId => "evil.bytecode.native-function";
    public object Value => Function;

    public bool IsEqualTo(IDynamicValueExtension other)
        => other.Value is NativeFunctionDelegate nativeFunction
        && Function == nativeFunction;

    public int GetValueHashCode()
        => Function.GetHashCode();

    public string ToDisplayString()
        => ToValueString();

    public string ToValueString()
        => $"NativeFunction {Function.Method.DeclaringType!.FullName}::{Function.Method.Name}";
}