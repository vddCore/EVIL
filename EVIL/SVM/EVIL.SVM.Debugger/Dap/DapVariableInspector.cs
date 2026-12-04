namespace EVIL.SVM.Debugger.Dap;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using EVIL.SVM.Debugger;
using EVIL.SVM.Debugger.Dap.Messages;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.VM.VIK.TypeSystem;
using IDynamicValueCollection = EVIL.VM.VIK.Collections.IDynamicValueCollection;
using PropertyTable = EVIL.VM.VIK.Collections.PropertyTable;
using DynamicTable = EVIL.VM.VIK.Collections.Table;
using DynamicArray = EVIL.VM.VIK.Collections.Array;

internal sealed class DapVariableInspector
{
    private readonly DapInspectionState _inspection;

    public DapVariableInspector(DapInspectionState inspection)
    {
        _inspection = inspection;
    }

    public void SetVariable(
        DapServerContext context,
        DapRequest request,
        int variableReference,
        string name,
        string expression)
    {
        if (!_inspection.TryGetVariableReference(variableReference, out var container)
            || !TryCreateVariableSetter(container, name, out var setValue))
        {
            context.SendErrorResponse(
                request.Seq,
                request.Command,
                $"Variable '{name}' is not writable."
            );
            return;
        }

        if (context.Session is not { } session || container.EvaluationFrame is not { } frame)
        {
            context.SendErrorResponse(
                request.Seq,
                request.Command,
                "The variable's execution frame is no longer available."
            );
            return;
        }

        var value = session.EvaluateInFrame(frame, expression, out var evaluationException);
        if (evaluationException != null)
        {
            context.SendErrorResponse(request.Seq, request.Command, evaluationException.Message);
            return;
        }

        try
        {
            if (!setValue(value))
            {
                context.SendErrorResponse(
                    request.Seq,
                    request.Command,
                    $"Variable '{name}' is no longer writable."
                );
                return;
            }

            context.SendSuccessResponse(request, new
            {
                value = FormatVariableValue(value),
                type = value.Type.ToString(),
                variablesReference = RegisterValueReference(value, frame)
            });
        }
        catch (Exception exception)
        {
            context.SendErrorResponse(request.Seq, request.Command, exception.Message);
        }
    }

    public int RegisterValueReference(DynamicValue value, ScriptStackFrame? evaluationFrame = null)
    {
        var collection = GetCollection(value);
        return collection == null
            ? 0
            : _inspection.RegisterCollectionReference(
                VariableContainer.ForCollection(collection, [], evaluationFrame)
            );
    }

    public List<object> CreateVariables(VariableContainer container, int start, int count)
    {
        if (container.ExceptionDetails is { } exceptionDetails)
        {
            return CreateExceptionVariables(exceptionDetails, start, count);
        }

        var variables = new List<object>();
        foreach (var entry in EnumerateVariables(container, start, count))
        {
            var value = entry.Value;
            var collection = GetCollection(value);
            var isCycle = collection != null && container.ContainsCollection(collection);
            var valueText = FormatVariableValue(value);

            if (entry.AccessorMethodName != null)
            {
                valueText += $" (via {entry.AccessorMethodName})";
            }

            if (isCycle)
            {
                valueText += " (cycle)";
            }

            var variablesReference = collection == null || isCycle
                ? 0
                : _inspection.RegisterCollectionReference(VariableContainer.ForCollection(
                    collection,
                    container.GetAncestorsForChild(),
                    container.EvaluationFrame));

            variables.Add(new
            {
                name = entry.Name,
                value = valueText,
                type = entry.Type ?? value.Type.ToString(),
                variablesReference
            });
        }

        return variables;
    }

    public string FormatVariableValue(DynamicValue value)
        => value.Type switch
        {
            DynamicValueType.Array => $"Array ({value.Array?.Length ?? 0})",
            DynamicValueType.Table => $"Table ({GetTableMemberCount(value.Table)})",
            DynamicValueType.Chunk => value.Extension?.ToValueString() ?? value.ToString(),
            _ => value.ToString()
        };

    public IReadOnlyList<KeyValuePair<string, DynamicValue>> GetFrameUpvalueVariables(
        ScriptStackFrame frame,
        IReadOnlyList<Upvalue> upvalues)
        => [..upvalues.Select((upvalue, index) => new KeyValuePair<string, DynamicValue>(
            frame.Chunk.TryGetUpvalueName(index, out var name) ? name : $"upvalue_{index}",
            upvalue.Get()
        ))];

    public bool TrySetFrameUpvalue(
        ScriptStackFrame frame,
        IReadOnlyList<Upvalue> upvalues,
        string variableName,
        DynamicValue value)
    {
        for (var i = 0; i < upvalues.Count; i++)
        {
            var name = frame.Chunk.TryGetUpvalueName(i, out var upvalueName)
                ? upvalueName
                : $"upvalue_{i}";

            if (name == variableName)
            {
                upvalues[i].Set(value);
                return true;
            }
        }

        return false;
    }

    public IReadOnlyList<KeyValuePair<string, DynamicValue>> GetGlobalVariables(DynamicTable globals)
        => [..globals.Select(entry => new KeyValuePair<string, DynamicValue>(
               FormatGlobalVariableName(entry.Key),
               entry.Value
           )
        ).OrderBy(
            entry => entry.Key,
            StringComparer.Ordinal
        )];

    public bool TrySetGlobalVariable(DynamicTable globals, string variableName, DynamicValue value)
    {
        foreach (var (key, _) in globals)
        {
            if (FormatGlobalVariableName(key) == variableName)
            {
                globals[key] = value;
                return true;
            }
        }

        return false;
    }

    private List<object> CreateExceptionVariables(DapExceptionDetails details, int start, int count)
    {
        var members = new List<(string Name, string Value, string Type, DapExceptionDetails? Child)>
        {
            ("message", details.Message, "String", null),
            ("typeName", details.TypeName, "String", null),
            ("fullTypeName", details.FullTypeName, "String", null)
        };

        if (!string.IsNullOrEmpty(details.StackTrace))
        {
            members.Add(("stackTrace", details.StackTrace, "String", null));
        }

        for (var i = 0; i < details.InnerException.Count; i++)
        {
            var innerException = details.InnerException[i];
            members.Add((
                $"innerException[{i}]",
                $"{innerException.TypeName}: {innerException.Message}",
                innerException.TypeName,
                innerException
            ));
        }

        return [..members
            .Skip(start)
            .Take(count)
            .Select(member => new
            {
                name = member.Name,
                value = member.Value,
                type = member.Type,
                variablesReference = member.Child == null
                    ? 0
                    : _inspection.RegisterVariableReference(VariableContainer.ForExceptionDetails(member.Child))
            })
        ];
    }

    private static IEnumerable<VariableEntry> EnumerateVariables(
        VariableContainer container,
        int start,
        int count)
    {
        if (container.IsScope)
        {
            foreach (var variable in container.GetScopeVariables().Skip(start).Take(count))
            {
                yield return new VariableEntry(variable.Key, variable.Value);
            }

            yield break;
        }

        if (container.Collection == null)
        {
            yield break;
        }

        foreach (var entry in EnumerateCollectionEntries(container.Collection).Skip(start).Take(count))
        {
            yield return entry;
        }
    }

    private static IEnumerable<VariableEntry> EnumerateCollectionEntries(IDynamicValueCollection collection)
    {
        var propertyTable = collection as PropertyTable;
        var keys = new HashSet<DynamicValue>();

        foreach (var (key, value) in collection)
        {
            keys.Add(key);
            if (propertyTable?.ContainsGetter(key) == true && propertyTable.TryGetValue(key, out var propertyValue))
            {
                yield return new VariableEntry(
                    $"get :: {FormatCollectionEntryName(collection, key)}",
                    propertyValue,
                    propertyTable.GetGetterMethodName(key)
                );
            }
            else
            {
                yield return new VariableEntry(FormatCollectionEntryName(collection, key), value);
            }
        }

        if (propertyTable == null)
        {
            yield break;
        }

        foreach (var key in propertyTable.GetterKeys)
        {
            if (keys.Add(key) && propertyTable.TryGetValue(key, out var propertyValue))
            {
                yield return new VariableEntry(
                    $"get :: {FormatCollectionEntryName(collection, key)}",
                    propertyValue,
                    propertyTable.GetGetterMethodName(key),
                    "Getter"
                );
            }
        }

        foreach (var key in propertyTable.SetterKeys)
        {
            yield return new VariableEntry(
                $"set :: {FormatCollectionEntryName(collection, key)}",
                new DynamicValue("<unreadable>"),
                propertyTable.GetSetterMethodName(key),
                "Setter"
            );
        }
    }

    private static IDynamicValueCollection? GetCollection(DynamicValue value)
        => value.Type switch
        {
            DynamicValueType.Array => value.Array,
            DynamicValueType.Table => value.Table,
            _ => null
        };

    private static bool TryCreateVariableSetter(
        VariableContainer container,
        string name,
        out Func<DynamicValue, bool> setValue)
    {
        if (container.IsScope && container.CanSetScopeVariable(name))
        {
            setValue = value => container.TrySetScopeVariable(name, value);
            return true;
        }

        if (container.Collection is { } collection
            && TryResolveCollectionKey(collection, name, out var key))
        {
            setValue = value =>
            {
                collection[key] = value;
                return true;
            };
            return true;
        }

        setValue = null!;
        return false;
    }

    private static bool TryResolveCollectionKey(
        IDynamicValueCollection collection,
        string variableName,
        out DynamicValue resolvedKey)
    {
        var propertyTable = collection as PropertyTable;
        foreach (var (key, _) in collection)
        {
            var name = FormatCollectionEntryName(collection, key);
            if (propertyTable?.ContainsGetter(key) == true)
            {
                name = $"get :: {name}";
            }

            if (name == variableName)
            {
                resolvedKey = key;
                return true;
            }
        }

        if (propertyTable != null)
        {
            foreach (var key in propertyTable.GetterKeys)
            {
                if ($"get :: {FormatCollectionEntryName(collection, key)}" == variableName)
                {
                    resolvedKey = key;
                    return true;
                }
            }

            foreach (var key in propertyTable.SetterKeys)
            {
                if ($"set :: {FormatCollectionEntryName(collection, key)}" == variableName)
                {
                    resolvedKey = key;
                    return true;
                }
            }
        }

        resolvedKey = DynamicValue.Nil;
        return false;
    }

    private static string FormatCollectionEntryName(IDynamicValueCollection collection, DynamicValue key)
        => collection is DynamicArray
            ? key.Number.ToString("0", CultureInfo.InvariantCulture)
            : FormatTableKey(key);

    private static string FormatTableKey(DynamicValue key)
    {
        var formattedKey = key.Type switch
        {
            DynamicValueType.String => JsonSerializer.Serialize(key.String),
            DynamicValueType.Number => key.Number.ToString("G", CultureInfo.InvariantCulture),
            DynamicValueType.Boolean => key.Boolean ? "true" : "false",
            DynamicValueType.Nil => "nil",
            DynamicValueType.Array => "<Array>",
            DynamicValueType.Table => "<Table>",
            _ => key.Type.ToString()
        };

        return $"[{formattedKey}]";
    }

    private static int GetTableMemberCount(DynamicTable? table)
    {
        if (table is not PropertyTable propertyTable)
        {
            return table?.Length ?? 0;
        }

        var count = table.Length;
        foreach (var key in propertyTable.GetterKeys)
        {
            if (!propertyTable.ContainsValue(key))
            {
                count++;
            }
        }

        foreach (var _ in propertyTable.SetterKeys)
        {
            count++;
        }

        return count;
    }

    private static string FormatGlobalVariableName(DynamicValue key)
        => key.Type == DynamicValueType.String
            ? key.String ?? string.Empty
            : FormatTableKey(key);
}