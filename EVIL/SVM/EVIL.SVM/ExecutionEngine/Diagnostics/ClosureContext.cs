namespace EVIL.SVM.ExecutionEngine.Diagnostics;

using System.Collections.Generic;
using EVIL.VM.VIK.TypeSystem;

public class ClosureContext
{
    public string EnclosedFunctionName { get; }
    public Dictionary<int, DynamicValue> Values { get; } = new();

    public ClosureContext(string enclosedFunctionName)
    {
        EnclosedFunctionName = enclosedFunctionName;
    }
}