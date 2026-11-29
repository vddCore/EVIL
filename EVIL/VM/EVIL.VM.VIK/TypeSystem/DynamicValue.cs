namespace EVIL.VM.VIK.TypeSystem;

using System;
using System.Globalization;
using System.IO;
using System.Text;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.Serialization;
using Collections_Array = EVIL.VM.VIK.Collections.Array;

public readonly struct DynamicValue : IEquatable<DynamicValue>
{
    public static readonly DynamicValue Nil = new();
    public static readonly DynamicValue One = new((double)1);
    public static readonly DynamicValue Zero = new((double)0);
    public static readonly DynamicValue True = new(true);
    public static readonly DynamicValue False = new(false);
    public static readonly DynamicValue EmptyString = new("");
        
    public readonly double Number;
    public readonly DynamicValueType Type;
    private readonly object? _reference;

    public bool Boolean => Number != 0;
    public DynamicValueType TypeCode => (DynamicValueType)(int)Number;
    public string? String => (string?)_reference;
    public Table? Table => (Table?)_reference;
    public Collections_Array? Array => (Collections_Array?)_reference;
    public IDynamicValueExtension? Extension => _reference as IDynamicValueExtension;
    public object? NativeObject => _reference;

    public T? GetExtensionValue<T>()
        => Extension?.Value is T value ? value : default;

    public DynamicValue()
    {
        _reference = null;
        
        Type = DynamicValueType.Nil;
        Number = 0;
    }
        
    public DynamicValue(double value)
    {
        _reference = null;
        
        Number = value;
        Type = DynamicValueType.Number;
    }

    public DynamicValue(string value)
    {
        _reference = value;
        
        Type = DynamicValueType.String;
        Number = 0;
    }

    public DynamicValue(char value)
    {
        _reference = value.ToString();
        
        Type = DynamicValueType.String;
        Number = 0;
    }

    public DynamicValue(bool value)
    {
        _reference = null;
        
        Number = value ? 1.0 : 0.0;
        Type = DynamicValueType.Boolean;
    }

    public DynamicValue(Table value)
    {
        _reference = value;
        
        Type = DynamicValueType.Table;
        Number = 0;
    }

    public DynamicValue(Collections_Array value)
    {
        _reference = value;
        
        Type = DynamicValueType.Array;
        Number = 0;
    }

    public DynamicValue(IDynamicValueExtension value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _reference = value;

        Type = value.ValueType;
        Number = 0;
    }

    public DynamicValue(DynamicValueType value)
    {
        _reference = null;
        
        Number = (double)(int)value;
        Type = DynamicValueType.TypeCode;
    }

    public DynamicValue(object? value)
    {
        if (value is IDynamicValueExtension extension)
        {
            _reference = extension;
            Type = extension.ValueType;
            Number = 0;
            return;
        }

        if (DynamicValueExtensionRegistry.TryCreate(value, out var registeredExtension))
        {
            _reference = registeredExtension;
            Type = registeredExtension!.ValueType;
            Number = 0;
            return;
        }

        _reference = value;
        Type = DynamicValueType.NativeObject;
        Number = 0;
    }

    public static bool IsTruth(DynamicValue value) 
        => value != Nil
           && value != Zero
           && value != False;

    public override string ToString()
    {
        var sb = new StringBuilder();

        sb.Append($"<{Type}>");

        switch (Type)
        {
            case DynamicValueType.Number:
                sb.Append(' ');
                sb.Append(Number);
                break;
                
            case DynamicValueType.String:
                sb.Append(' ');
                sb.Append($"\"{String}\"");
                break;
                
            case DynamicValueType.Boolean:
                sb.Append(' ');
                sb.Append(Boolean);
                break;

            case DynamicValueType.Error:
            {
                sb.Append(Extension?.ToDisplayString() ?? "");
                break;
            }
                
            case DynamicValueType.Nil:
                break;
                
            default:
                sb.Append(' ');
                sb.Append($"<String> \"{ConvertToDisplayString()}\"");
                break;
        }

        return sb.ToString();
    }

    public bool Equals(DynamicValue other) 
    {
        if (Type != other.Type) return false;

        if (_reference is IDynamicValueExtension extension
            && other._reference is IDynamicValueExtension otherExtension)
        {
            return extension.IsEqualTo(otherExtension);
        }

        return Type switch
        {
            DynamicValueType.Nil => true,
            DynamicValueType.Number => Number.Equals(other.Number),
            DynamicValueType.Boolean => (Number != 0) == (other.Number != 0),
            DynamicValueType.TypeCode => (int)Number == (int)other.Number,
            DynamicValueType.String => ReferenceEquals(_reference, other._reference) || String == other.String,
            DynamicValueType.NativeObject => Equals(_reference, other._reference) 
                                          || (_reference != null 
                                              && other._reference != null 
                                              && _reference.GetType() == other._reference.GetType() 
                                              && _reference.ToString() == other._reference.ToString()),
            _ => Equals(_reference, other._reference)
        };
    }

    public override bool Equals(object? obj) 
        => obj is DynamicValue other 
           && Equals(other);

    public override int GetHashCode()
    {
        if (_reference is IDynamicValueExtension extension)
        {
            return extension.GetValueHashCode();
        }

        return Type switch
        {
            DynamicValueType.Nil => 0,
            DynamicValueType.Number => HashCode.Combine((int)Type, Number),
            DynamicValueType.Boolean => HashCode.Combine((int)Type, Boolean),
            DynamicValueType.TypeCode => HashCode.Combine((int)Type, (int)TypeCode),
            _ => HashCode.Combine((int)Type, _reference)
        };
    }

    public static bool operator ==(DynamicValue left, DynamicValue right) 
        => left.Equals(right);

    public static bool operator !=(DynamicValue left, DynamicValue right) 
        => !left.Equals(right);

    public static implicit operator DynamicValue(double value) => new(value);
    public static implicit operator DynamicValue(string value) => new(value);
    public static implicit operator DynamicValue(char value) => new(value.ToString());
    public static implicit operator DynamicValue(bool value) => new(value);
    public static implicit operator DynamicValue(Table value) => new(value);
    public static implicit operator DynamicValue(Collections_Array value) => new(value);
    public static implicit operator DynamicValue(DynamicValueType value) => new(value);
    public static DynamicValue FromObject(object value) => new(value);
    public static DynamicValue FromExtension(IDynamicValueExtension value) => new(value);

    public void Serialize(Stream stream, bool throwOnUnsupported = false)
        => DynamicValueSerializerRegistry.GetRequired().Serialize(this, stream, throwOnUnsupported);

    public void Serialize(
        Stream stream,
        IDynamicValueSerializer serializer,
        bool throwOnUnsupported = false)
        => serializer.Serialize(this, stream, throwOnUnsupported);

    public static DynamicValue Deserialize(Stream stream, bool throwOnErrors = false)
        => DynamicValueSerializerRegistry.GetRequired().Deserialize(stream, throwOnErrors);

    public static DynamicValue Deserialize(
        Stream stream,
        IDynamicValueSerializer serializer,
        bool throwOnErrors = false)
        => serializer.Deserialize(stream, throwOnErrors);

    public bool IsValueEqualTo(DynamicValue other)
    {
        if (Type != other.Type)
        {
            return false;
        }

        if (_reference is IDynamicValueExtension extension
            && other._reference is IDynamicValueExtension otherExtension)
        {
            return extension.IsEqualTo(otherExtension);
        }

        return Type switch
        {
            DynamicValueType.Nil => true,
            DynamicValueType.Number => Number.Equals(other.Number),
            DynamicValueType.Boolean => Boolean == other.Boolean,
            DynamicValueType.TypeCode => TypeCode == other.TypeCode,
            DynamicValueType.String => String == other.String,
            DynamicValueType.NativeObject => ReferenceEquals(_reference, other._reference),
            _ => Equals(_reference, other._reference)
        };
    }

    public static explicit operator double(DynamicValue value)
    {
        return value.Type != DynamicValueType.Number 
            ? throw new InvalidCastException($"Cannot cast dynamic type '{value.Type}' to a Number.") 
            : value.Number;
    }
        
    public static explicit operator float(DynamicValue value)
    {
        return value.Type != DynamicValueType.Number
            ? throw new InvalidCastException($"Cannot cast dynamic type '{value.Type}' to a Number.")
            : (float)value.Number;
    }
        
    public static explicit operator int(DynamicValue value)
    {
        return value.Type != DynamicValueType.Number
            ? throw new InvalidCastException($"Cannot cast dynamic type '{value.Type}' to a Number.")
            : (int)value.Number;
    }
        
    public static explicit operator uint(DynamicValue value)
    {
        return value.Type != DynamicValueType.Number
            ? throw new InvalidCastException($"Cannot cast dynamic type '{value.Type}' to a Number.")
            : (uint)value.Number;
    }
        
    public static explicit operator long(DynamicValue value)
    {
        return value.Type != DynamicValueType.Number
            ? throw new InvalidCastException($"Cannot cast dynamic type '{value.Type}' to a Number.")
            : (long)value.Number;
    }
        
    public static explicit operator ulong(DynamicValue value)
    {
        return value.Type != DynamicValueType.Number
            ? throw new InvalidCastException($"Cannot cast dynamic type '{value.Type}' to a Number.")
            : (ulong)value.Number;
    }
        
    public static explicit operator string(DynamicValue value)
        => value.ConvertToDisplayString();

    public static explicit operator bool(DynamicValue value)
    {
        return value.Type != DynamicValueType.Boolean 
            ? throw new InvalidCastException($"Cannot cast dynamic type '{value.Type}' to a Boolean.") 
            : value.Boolean;
    }

    public static explicit operator Table(DynamicValue value)
    {
        return value.Type != DynamicValueType.Table 
            ? throw new InvalidCastException($"Cannot cast dynamic type '{value.Type}' to a Table.")
            : value.Table!;
    }

    public static explicit operator Collections_Array(DynamicValue value)
    {
        return value.Type != DynamicValueType.Array 
            ? throw new InvalidCastException($"Cannot cast dynamic type '{value.Type}' to an Array.") 
            : value.Array!;
    }

    public static explicit operator DynamicValueType(DynamicValue value)
    {
        return value.Type != DynamicValueType.TypeCode 
            ? throw new InvalidCastException($"Cannot cast dynamic type '{value.Type}' to a TypeCode") 
            : value.TypeCode;
    }
        
    public static object ToObject(DynamicValue value)
    {
        return value.Type != DynamicValueType.NativeObject 
            ? throw new InvalidCastException($"Cannot cast dynamic type '{value.Type}' to a NativeObject.") 
            : value.NativeObject!;
    }        

    private string ConvertToDisplayString()
    {
        return Type switch
        {
            DynamicValueType.Nil => "nil",
            DynamicValueType.Number => Number.ToString(CultureInfo.InvariantCulture),
            DynamicValueType.String => String!,
            DynamicValueType.Boolean => Boolean.ToString().ToLowerInvariant(),
            DynamicValueType.Table => $"Table {Table!.Length}",
            DynamicValueType.Array => $"Array {Array!.Length}",
            DynamicValueType.TypeCode => TypeCode switch
            {
                DynamicValueType.Chunk => "Function",
                DynamicValueType.TypeCode => "Type",
                _ => TypeCode.ToString()
            },
            DynamicValueType.NativeObject => NativeObject == null
                ? "NativeObject null"
                : $"NativeObject {NativeObject.GetType().FullName} ({NativeObject})",
            _ => Extension?.ToValueString()
                 ?? throw new InvalidOperationException($"No extension value is available for '{Type}'.")
        };
    }
}