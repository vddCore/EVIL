namespace EVIL.SVM.ExecutionEngine.Diagnostics;

using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.VM.VIK.TypeSystem;

public delegate DynamicValue NativeFunction(Fiber context, params DynamicValue[] args);