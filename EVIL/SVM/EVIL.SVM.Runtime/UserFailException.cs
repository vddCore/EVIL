namespace EVIL.SVM.Runtime;

using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.VM.VIK.TypeSystem;

public class UserFailException : EvilRuntimeException
{
    public Fiber Fiber { get; }
    public DynamicValue[] Arguments { get; }

    public UserFailException(string message, Fiber fiber, DynamicValue[] arguments) 
        : base(message)
    {
        Fiber = fiber;
        Arguments = arguments;
    }
}