namespace EVIL.SVM.ExecutionEngine.Diagnostics;

using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.VM.VIK.TypeSystem;

public delegate DynamicValue NativeFunctionDelegate(
    Fiber context,
    params DynamicValue[] args
);