namespace EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;

using System;
using EVIL.SVM.ExecutionEngine.Concurrency;

public delegate void FiberCrashHandler(Fiber fiber, Exception exception);