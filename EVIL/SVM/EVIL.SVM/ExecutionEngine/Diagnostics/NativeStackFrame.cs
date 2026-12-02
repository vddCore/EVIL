namespace EVIL.SVM.ExecutionEngine.Diagnostics;

public sealed record NativeStackFrame(NativeFunctionDelegate NativeFunction)
    : StackFrame
{
    public bool HasThrown { get; internal set; }

    public override string ToString()
        => $"clr!{NativeFunction.Method.DeclaringType!.FullName}::{NativeFunction.Method.Name}";
}