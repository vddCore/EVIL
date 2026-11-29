namespace EVIL.VM.ExecutionEngine.Serialization;

using System.IO;
using System.Runtime.CompilerServices;
using EVIL.VM.ExecutionEngine.TypeSystem;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.Serialization;
using EVIL.VM.VIK.TypeSystem;

internal sealed class BytecodeDynamicValueSerializerAdapter : IDynamicValueSerializer
{
    public void Serialize(DynamicValue value, Stream stream, bool throwOnUnsupported = false)
        => DynamicValueSerializer.Serialize(value, stream, throwOnUnsupported);

    public DynamicValue Deserialize(Stream stream, bool throwOnErrors = false)
        => DynamicValueSerializer.Deserialize(stream, throwOnErrors);

    public void SerializeTable(Table table, Stream stream)
        => TableSerializer.Serialize(table, stream);

    public Table DeserializeTable(Stream stream)
        => TableSerializer.Deserialize(stream);
}

internal static class BytecodeDynamicValueSerializerRegistration
{
    [ModuleInitializer]
    internal static void Register()
        => DynamicValueSerializerRegistry.Register(new BytecodeDynamicValueSerializerAdapter());
}