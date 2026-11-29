namespace EVIL.SVM.ExecutionEngine;

using System;
using EVIL.VM.VIK;

public class RecoverableVirtualMachineException : VirtualMachineException, IRecoverableRuntimeException
{
    internal RecoverableVirtualMachineException(string message, Exception innerException) 
        : base(message, innerException)
    {
    }

    internal RecoverableVirtualMachineException(string message)
        : base(message)
    {
    }
}