namespace EVIL.SVM.Debugger.Dap;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;

internal static class DapExceptionInfoBuilder
{
    private const int MaximumDepth = 32;
    private const string MaximumDepthMessage = "Maximum exception detail depth reached.";

    public static DapExceptionContext Create(Exception exception, Fiber fiber)
    {
        var callStack = exception is UserUnhandledExceptionException userException
            ? userException.EvilStackTrace
            : fiber.CallStack.ToArray();
        
        var stackFrames = callStack.OfType<ScriptStackFrame>()
                                   .ToArray();
        
        var stackTrace = Fiber.StackTrace(callStack);
        
        var details = CreateExceptionDetails(
            exception,
            stackTrace,
            0,
            new HashSet<Exception>(ReferenceEqualityComparer.Instance),
            new HashSet<object>(ReferenceEqualityComparer.Instance)
        );

        return new DapExceptionContext(details, stackFrames);
    }

    public static DapExceptionDetails CreateEvaluationDetails(Exception exception)
    {
        var stackTrace = exception is UserUnhandledExceptionException userException
            ? Fiber.StackTrace(userException.EvilStackTrace)
            : exception.StackTrace;

        return CreateExceptionDetails(
            exception,
            stackTrace,
            0,
            new HashSet<Exception>(ReferenceEqualityComparer.Instance),
            new HashSet<object>(ReferenceEqualityComparer.Instance)
        );
    }

    private static DapExceptionDetails CreateExceptionDetails(
        Exception exception,
        string? stackTrace,
        int depth,
        HashSet<Exception> visitedExceptions,
        HashSet<object> visitedValues)
    {
        if (depth >= MaximumDepth)
        {
            return MaximumDepthDetails(
                exception.GetType().Name,
                exception.GetType().FullName ?? exception.GetType().Name
            );
        }

        if (!visitedExceptions.Add(exception))
        {
            return CircularReferenceDetails(
                exception.GetType().Name,
                exception.GetType().FullName ?? exception.GetType().Name
            );
        }

        var message = exception.Message;
        var typeName = exception.GetType().Name;
        var fullTypeName = exception.GetType().FullName ?? typeName;
        var innerExceptions = new List<DapExceptionDetails>();

        if (exception is UserUnhandledExceptionException userException)
        {
            var userDetails = CreateDynamicExceptionDetails(
                userException.EvilExceptionObject,
                depth + 1,
                visitedExceptions,
                visitedValues
            );
            
            
            message = userDetails.Message;
            typeName = userDetails.TypeName;
            fullTypeName = userDetails.FullTypeName;
            
            innerExceptions.AddRange(userDetails.InnerException);
        }

        if (exception is AggregateException aggregateException)
        {
            foreach (var innerException in aggregateException.InnerExceptions)
            {
                innerExceptions.Add(
                    CreateExceptionDetails(
                        innerException,
                        innerException.StackTrace,
                        depth + 1,
                        visitedExceptions,
                        visitedValues
                    )
                );
            }
        }
        else if (exception.InnerException is { } innerException)
        {
            innerExceptions.Add(
                CreateExceptionDetails(
                    innerException,
                    innerException.StackTrace,
                    depth + 1,
                    visitedExceptions,
                    visitedValues
                )
            );
        }

        return new DapExceptionDetails(
            message,
            typeName,
            fullTypeName,
            stackTrace,
            innerExceptions
        );
    }

    private static DapExceptionDetails CreateDynamicExceptionDetails(
        DynamicValue value,
        int depth,
        HashSet<Exception> visitedExceptions,
        HashSet<object> visitedValues)
    {
        if (depth >= MaximumDepth)
        {
            return MaximumDepthDetails(
                GetDynamicTypeName(value),
                GetDynamicFullTypeName(value)
            );
        }

        if (value.NativeObject is Exception nativeException)
        {
            return CreateExceptionDetails(
                nativeException,
                nativeException.StackTrace,
                depth + 1,
                visitedExceptions,
                visitedValues);
        }

        var identity = GetReferenceIdentity(value);
        if (identity != null && !visitedValues.Add(identity))
        {
            return CircularReferenceDetails(
                GetDynamicTypeName(value),
                GetDynamicFullTypeName(value)
            );
        }

        var message = GetDynamicMessage(value);
        var innerExceptions = new List<DapExceptionDetails>();

        if (TryGetUserData(value, "cause", out var cause) && cause.Type != DynamicValueType.Nil)
        {
            innerExceptions.Add(
                CreateDynamicExceptionDetails(
                    cause,
                    depth + 1,
                    visitedExceptions,
                    visitedValues
                )
            );
        }

        if (TryGetUserData(value, "native_exception", out var nativeValue)
            && nativeValue.NativeObject is Exception causeException)
        {
            innerExceptions.Add(
                CreateExceptionDetails(
                    causeException,
                    causeException.StackTrace,
                    depth + 1,
                    visitedExceptions,
                    visitedValues
                )
            );
        }

        return new DapExceptionDetails(
            message,
            GetDynamicTypeName(value),
            GetDynamicFullTypeName(value),
            null,
            innerExceptions
        );
    }

    private static bool TryGetUserData(DynamicValue value, string key, out DynamicValue field)
    {
        var dynamicKey = new DynamicValue(key);
        
        if (value.Type == DynamicValueType.Error && value.GetExtensionValue<Error>() is { } error
            && error.Contains(dynamicKey))
        {
            field = error[dynamicKey];
            return true;
        }

        if (value.Type == DynamicValueType.Table 
            && value.Table is { } table
            && table.TryGetValue(dynamicKey, out field))
        {
            return true;
        }

        field = DynamicValue.Nil;
        return false;
    }

    private static string GetDynamicMessage(DynamicValue value)
    {
        if (value.Type == DynamicValueType.Error
            && value.GetExtensionValue<Error>()?.Message is { } errorMessage)
        {
            return errorMessage;
        }

        if (TryGetUserData(value, "msg", out var message)
            && message.Type == DynamicValueType.String)
        {
            return message.String ?? string.Empty;
        }

        if (TryGetUserData(value, "message", out message)
            && message.Type == DynamicValueType.String)
        {
            return message.String ?? string.Empty;
        }

        return value.Type switch
        {
            DynamicValueType.Nil => "nil",
            DynamicValueType.String => value.String ?? string.Empty,
            DynamicValueType.Number => value.Number.ToString(CultureInfo.InvariantCulture),
            DynamicValueType.Boolean => value.Boolean ? "true" : "false",
            DynamicValueType.Error => "Error",
            DynamicValueType.Table => "Table",
            DynamicValueType.Array => "Array",
            DynamicValueType.NativeObject => "native object",
            _ => value.Type.ToString()
        };
    }

    private static string GetDynamicTypeName(DynamicValue value)
        => value.Type switch
        {
            DynamicValueType.Error => "Error",
            DynamicValueType.Table => "Table",
            DynamicValueType.Array => "Array",
            _ => value.Type.ToString()
        };

    private static string GetDynamicFullTypeName(DynamicValue value)
        => value.Type switch
        {
            DynamicValueType.Error => typeof(Error).FullName ?? "EVIL Error",
            DynamicValueType.Table => typeof(Table).FullName ?? "EVIL Table",
            DynamicValueType.Array => typeof(VM.VIK.Collections.Array).FullName ?? "EVIL Array",
            _ => value.Type.ToString()
        };

    private static object? GetReferenceIdentity(DynamicValue value)
        => value.Type switch
        {
            DynamicValueType.Error => value.GetExtensionValue<Error>(),
            DynamicValueType.Table => value.Table,
            DynamicValueType.Array => value.Array,
            DynamicValueType.NativeObject => value.NativeObject,
            _ => null
        };

    private static DapExceptionDetails MaximumDepthDetails(string typeName, string fullTypeName)
        => new(MaximumDepthMessage, typeName, fullTypeName, null, []);

    private static DapExceptionDetails CircularReferenceDetails(string typeName, string fullTypeName)
        => new("Circular exception reference.", typeName, fullTypeName, null, []);
}