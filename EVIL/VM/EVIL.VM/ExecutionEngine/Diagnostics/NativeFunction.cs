namespace EVIL.VM.ExecutionEngine.Diagnostics;

using EVIL.VM.ExecutionEngine.Concurrency;
using EVIL.VM.ExecutionEngine.TypeSystem;
using EVIL.VM.VIK.TypeSystem;

public delegate DynamicValue NativeFunction(Fiber context, params DynamicValue[] args);