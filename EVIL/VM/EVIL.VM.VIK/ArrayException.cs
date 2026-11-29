namespace EVIL.VM.VIK;

using System;

public class ArrayException : InvalidOperationException, IRecoverableRuntimeException
{
    public ArrayException(string message, Exception innerException) 
        : base(message, innerException)
    {
    }

    public ArrayException(string message)
        : base(message)
    {
    }
}