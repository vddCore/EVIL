namespace EVIL.VM.ExecutionEngine.Diagnostics;

using System.Runtime.CompilerServices;
using EVIL.VM.ExecutionEngine.TypeSystem;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;

public sealed class Error : IDynamicValueExtension
{
    private Table UserData { get; } = new();
        
    public int Length => UserData.Length;

    public string? Message
    {
        get
        {
            if (UserData["msg"].Type == DynamicValueType.String)
            {
                return UserData["msg"].String!;
            }

            return null;
        }

        set => UserData["msg"] = value ?? DynamicValue.Nil;
    }

    public DynamicValue this[DynamicValue key]
    {
        get => UserData[key];
        set => UserData[key] = value;
    }

    public Error()
    {
    }

    public Error(Table userData)
    {
        UserData = userData;
    }
        
    public Error(string message)
    {
        Message = message;
    }
        
    public Error(Table userData, string message)
    {
        UserData = userData;
        Message = message;
    }

    public bool Contains(DynamicValue key)
        => UserData.Contains(key);

    public bool IsDeeplyEqualTo(Error other)
        => UserData.IsDeeplyEqualTo(other.UserData);

    DynamicValueType IDynamicValueExtension.ValueType => DynamicValueType.Error;
    string IDynamicValueExtension.ExtensionId => "evil.bytecode.error";
    object IDynamicValueExtension.Value => this;

    bool IDynamicValueExtension.IsEqualTo(IDynamicValueExtension other)
        => other.Value is Error error && ReferenceEquals(this, error);

    int IDynamicValueExtension.GetValueHashCode()
        => RuntimeHelpers.GetHashCode(this);

    string IDynamicValueExtension.ToDisplayString()
        => Message is { } message ? $"'{message}'" : $"[{Length} userdata record(s)]";

    string IDynamicValueExtension.ToValueString()
        => Message is { } message ? $"Error[{message}]" : $"Error[{Length}]";
}