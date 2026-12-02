namespace EVIL.SVM.Debugger;

using System;
using System.Collections.Generic;
using System.Linq;
using EVIL.SVM.Debugger.Dap;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;

internal sealed class VariableContainer
{
    private readonly Func<IReadOnlyList<KeyValuePair<string, DynamicValue>>>? _scopeVariables;
    private readonly Func<string, DynamicValue, bool>? _setScopeVariable;

    public IDynamicValueCollection? Collection { get; }
    public DapExceptionDetails? ExceptionDetails { get; }
    public ScriptStackFrame? EvaluationFrame { get; }
    private IReadOnlyList<IDynamicValueCollection> Ancestors { get; }
    public bool IsScope => _scopeVariables != null;

    private VariableContainer(
        Func<IReadOnlyList<KeyValuePair<string, DynamicValue>>>? scopeVariables,
        Func<string, DynamicValue, bool>? setScopeVariable,
        IDynamicValueCollection? collection,
        IReadOnlyList<IDynamicValueCollection> ancestors,
        ScriptStackFrame? evaluationFrame = null,
        DapExceptionDetails? exceptionDetails = null)
    {
        _scopeVariables = scopeVariables;
        _setScopeVariable = setScopeVariable;
        Collection = collection;
        Ancestors = ancestors;
        EvaluationFrame = evaluationFrame;
        ExceptionDetails = exceptionDetails;
    }

    public static VariableContainer ForScope(IReadOnlyDictionary<string, DynamicValue> variables)
        => ForScope(() => [..variables]);

    public static VariableContainer ForScope(IReadOnlyList<KeyValuePair<string, DynamicValue>> variables)
        => ForScope(() => variables);

    private static VariableContainer ForScope(
        Func<IReadOnlyList<KeyValuePair<string, DynamicValue>>> variables)
        => new(variables, null, null, []);

    public static VariableContainer ForScope(
        Func<IReadOnlyList<KeyValuePair<string, DynamicValue>>> variables,
        Func<string, DynamicValue, bool> setVariable,
        ScriptStackFrame evaluationFrame)
        => new(variables, setVariable, null, [], evaluationFrame);

    public static VariableContainer ForCollection(
        IDynamicValueCollection collection,
        IReadOnlyList<IDynamicValueCollection> ancestors,
        ScriptStackFrame? evaluationFrame = null)
        => new(null, null, collection, ancestors, evaluationFrame);

    public static VariableContainer ForExceptionDetails(DapExceptionDetails details)
        => new(null, null, null, [], exceptionDetails: details);

    public IReadOnlyList<KeyValuePair<string, DynamicValue>> GetScopeVariables()
        => _scopeVariables?.Invoke() ?? [];

    public bool CanSetScopeVariable(string name)
        => _setScopeVariable != null
           && GetScopeVariables().Any(variable => variable.Key == name);

    public bool TrySetScopeVariable(string name, DynamicValue value)
        => CanSetScopeVariable(name)
           && _setScopeVariable!(name, value);

    public bool ContainsCollection(IDynamicValueCollection collection)
        => ReferenceEquals(Collection, collection)
           || Ancestors.Any(ancestor => ReferenceEquals(ancestor, collection));

    public bool HasSameCollectionInspectionContext(VariableContainer other)
    {
        if (!ReferenceEquals(Collection, other.Collection)
            || !ReferenceEquals(EvaluationFrame, other.EvaluationFrame)
            || Ancestors.Count != other.Ancestors.Count)
        {
            return false;
        }

        for (var i = 0; i < Ancestors.Count; i++)
        {
            if (!ReferenceEquals(Ancestors[i], other.Ancestors[i]))
            {
                return false;
            }
        }

        return true;
    }

    public IReadOnlyList<IDynamicValueCollection> GetAncestorsForChild()
        => Collection == null
            ? Ancestors
            : [..Ancestors, Collection];
}