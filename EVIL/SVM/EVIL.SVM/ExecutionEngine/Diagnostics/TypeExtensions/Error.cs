namespace EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;

using System.Runtime.CompilerServices;
using EVIL.SVM.ExecutionEngine.TypeSystem;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;

public sealed class Error : IDynamicValueExtension
{
    private Table UserData { get; } = new();
    public string? TypeIdentifier { get; }

    public int Length => UserData.Length;
    
    DynamicValueType IDynamicValueExtension.ValueType => DynamicValueType.Error;
    string IDynamicValueExtension.ExtensionId => "evil.bytecode.error";
    object IDynamicValueExtension.Value => this;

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
        get => TypeIdentifier != null && IsTypeKey(key)
            ? new DynamicValue(TypeIdentifier)
            : UserData[key];
        
        set
        {
            if (TypeIdentifier != null && IsTypeKey(key))
            {
                throw new UnsupportedDynamicValueOperationException(
                    "The type identifier of a typed error is read-only."
                );
            }

            UserData[key] = value;
        }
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

    public Error(Table userData, string? message, string? typeIdentifier)
    {
        UserData = userData;
        TypeIdentifier = typeIdentifier;

        if (message != null)
        {
            Message = message;
        }
    }

    private static bool IsTypeKey(DynamicValue key)
        => key is { Type: DynamicValueType.String, String: "type" };

    public bool Contains(DynamicValue key)
        => UserData.Contains(key);

    public bool IsDeeplyEqualTo(Error other)
        => UserData.IsDeeplyEqualTo(other.UserData);

    bool IDynamicValueExtension.IsEqualTo(IDynamicValueExtension other)
        => other.Value is Error error && ReferenceEquals(this, error);

    int IDynamicValueExtension.GetValueHashCode()
        => RuntimeHelpers.GetHashCode(this);

    string IDynamicValueExtension.ToDisplayString()
        => Message is { } message ? $"'{message}'" : $"[{Length} userdata record(s)]";

    string IDynamicValueExtension.ToValueString()
        => Message is { } message ? $"Error[{message}]" : $"Error[{Length}]";
}