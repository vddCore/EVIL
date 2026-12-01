namespace EVIL.SVM.Debugger.Dap;

using EVIL.SVM.ExecutionEngine.Diagnostics;

internal sealed record DapExceptionContext(
    DapExceptionDetails Details,
    ScriptStackFrame[] StackFrames
);
