namespace EVIL.SVM.ExecutionEngine.TypeSystem;

public sealed class UnsupportedDynamicValueOperationException : RecoverableVirtualMachineException
{
    internal UnsupportedDynamicValueOperationException(string message) 
        : base(message)
    {
    }
}