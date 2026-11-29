namespace EVIL.VM.VIK.Serialization;

using System.IO;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;

public interface IDynamicValueSerializer
{
    void Serialize(DynamicValue value, Stream stream, bool throwOnUnsupported = false);
    DynamicValue Deserialize(Stream stream, bool throwOnErrors = false);

    void SerializeTable(Table table, Stream stream)
        => Serialize(new DynamicValue(table), stream);

    Table DeserializeTable(Stream stream)
        => Deserialize(stream).Table
           ?? throw new InvalidDataException("The serialized dynamic value is not a table.");
}