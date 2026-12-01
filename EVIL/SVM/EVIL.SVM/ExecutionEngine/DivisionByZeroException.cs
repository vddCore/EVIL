namespace EVIL.SVM.ExecutionEngine;

public class DivisionByZeroException : RecoverableVirtualMachineException
{
    internal DivisionByZeroException(string? message = null)
        : base(message ?? "Attempt to divide by zero.")
    {
    }
}