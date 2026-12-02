namespace EVIL.VM.VIK.TypeSystem;

using System;
using System.Collections.Generic;

public sealed class DynamicValueExtension<T> : IDynamicValueExtension
{
    private readonly IEqualityComparer<T> _equalityComparer;
    private readonly Func<T, string> _displayFormatter;
    private readonly Func<T, string> _valueFormatter;

    public DynamicValueType ValueType { get; }
    public string ExtensionId { get; }
    public T Value { get; }
    object IDynamicValueExtension.Value => Value!;

    public DynamicValueExtension(
        DynamicValueType valueType,
        T value,
        IEqualityComparer<T> equalityComparer,
        Func<T, string> displayFormatter,
        Func<T, string> valueFormatter,
        string? extensionId = null)
    {
        if (valueType == DynamicValueType.Extension)
        {
            DynamicValueExtensionIdValidator.Validate(
                extensionId,
                nameof(extensionId)
            );
        }

        ValueType = valueType;
        ExtensionId = extensionId ?? string.Empty;
        Value = value;
        
        _equalityComparer = equalityComparer ?? throw new ArgumentNullException(
            nameof(equalityComparer)
        );
        
        _displayFormatter = displayFormatter ?? throw new ArgumentNullException(
            nameof(displayFormatter)
        );
        
        _valueFormatter = valueFormatter ?? throw new ArgumentNullException(
            nameof(valueFormatter)
        );
    }

    public bool IsEqualTo(IDynamicValueExtension other)
        => other is DynamicValueExtension<T> extension
           && ValueType == extension.ValueType
           && ExtensionId == extension.ExtensionId
           && _equalityComparer.Equals(Value, extension.Value);

    public int GetValueHashCode()
    {
        return HashCode.Combine(
            (int)ValueType,
            ExtensionId, 
            _equalityComparer.GetHashCode(Value!)
        );
    }

    public string ToDisplayString()
        => _displayFormatter(Value);

    public string ToValueString()
        => _valueFormatter(Value);
}