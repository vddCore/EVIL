namespace EVIL.VM.VIK.Collections;

using EVIL.VM.VIK.TypeSystem;

public interface IWriteableObject
{
    DynamicValue this[DynamicValue key] { set; }
    void Set(DynamicValue key, DynamicValue value);
}