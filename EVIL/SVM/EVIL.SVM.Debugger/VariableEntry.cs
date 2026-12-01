namespace EVIL.SVM.Debugger;

using EVIL.VM.VIK.TypeSystem;

internal sealed record VariableEntry(
    string Name,
    DynamicValue Value,
    string? AccessorMethodName = null,
    string? Type = null
);