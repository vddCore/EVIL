namespace EVIL.VM.VIK.Collections;

using EVIL.VM.VIK.TypeSystem;

public interface IIndexableObject
{
    DynamicValue this[DynamicValue key] { get; }
    DynamicValue Index(DynamicValue key);
}