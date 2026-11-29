namespace EVIL.VM.VIK.TypeSystem;

public enum DynamicValueType
{
    Nil,
    Number,
    String,
    Boolean,
    Table,
    Array,
    Fiber,
    Chunk,
    Error,
    TypeCode,
    NativeFunction,
    NativeObject,
    Extension
}