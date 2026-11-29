namespace EVIL.VM.ExecutionEngine.Diagnostics;

using System.Runtime.CompilerServices;
using EVIL.VM.ExecutionEngine.TypeSystem;
using EVIL.VM.VIK.TypeSystem;

public sealed class NativeFunctionExtension(NativeFunction function) : IDynamicValueExtension
{
    public NativeFunction Function { get; } = function;

    public DynamicValueType ValueType => DynamicValueType.NativeFunction;
    public string ExtensionId => "evil.bytecode.native-function";
    public object Value => Function;

    public bool IsEqualTo(IDynamicValueExtension other)
        => other.Value is NativeFunction nativeFunction && Function == nativeFunction;

    public int GetValueHashCode()
        => Function.GetHashCode();

    public string ToDisplayString()
        => ToValueString();

    public string ToValueString()
        => $"NativeFunction {Function.Method.DeclaringType!.FullName}::{Function.Method.Name}";
}

internal static class NativeFunctionExtensionRegistration
{
    [ModuleInitializer]
    internal static void Register()
        => DynamicValueExtensionRegistry.Register<NativeFunction>(
            function => new NativeFunctionExtension(function)
        );
}