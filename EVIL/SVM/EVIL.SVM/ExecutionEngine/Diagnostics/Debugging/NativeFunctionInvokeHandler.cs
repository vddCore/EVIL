namespace EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;

using EVIL.SVM.ExecutionEngine.Concurrency;

public delegate void NativeFunctionInvokeHandler(Fiber fiber, NativeFunction nativeFunction);