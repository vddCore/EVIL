namespace EVIL.VM.VIK.TypeSystem;

public interface IDynamicValueExtension
{
    DynamicValueType ValueType { get; }
    string ExtensionId { get; }
    object Value { get; }
    
    bool IsEqualTo(IDynamicValueExtension other);
    int GetValueHashCode();
    
    string ToDisplayString();
    string ToValueString();
}