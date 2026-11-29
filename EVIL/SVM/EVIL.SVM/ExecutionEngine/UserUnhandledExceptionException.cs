namespace EVIL.SVM.ExecutionEngine;

using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.VM.VIK.TypeSystem;

public class UserUnhandledExceptionException : VirtualMachineException
{
    public DynamicValue EvilExceptionObject { get; }
    public StackFrame[] EvilStackTrace { get; }

    internal UserUnhandledExceptionException(string message, DynamicValue evilExceptionObject, StackFrame[] evilStackTrace)
        : base(message)
    {
        EvilExceptionObject = evilExceptionObject;
        EvilStackTrace = evilStackTrace;
    }
}