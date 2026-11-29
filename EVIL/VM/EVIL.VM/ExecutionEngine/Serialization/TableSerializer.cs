namespace EVIL.VM.ExecutionEngine.Serialization;

using System;
using System.IO;
using System.Text;
using EVIL.VM.ExecutionEngine.TypeSystem;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;

internal static class TableSerializer
{
    public static void Serialize(Table table, Stream stream)
    {
        using (var bw = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            bw.Write("EVT"u8.ToArray());
            bw.Write(table.Length);

            foreach (var (key, value) in table)
            {
                if (key.Type == DynamicValueType.Table && ReferenceEquals(key.Table, table))
                {
                    throw new SerializationException("Circular reference in table key.");
                }

                if (value.Type == DynamicValueType.Table && ReferenceEquals(value.Table, table))
                {
                    throw new SerializationException("Circular reference in table value.");
                }

                DynamicValueSerializer.Serialize(key, stream);
                DynamicValueSerializer.Serialize(value, stream);
            }

            bw.Write(table.HasMetaTable);
            if (table.HasMetaTable)
            {
                Serialize(table.MetaTable!, stream);
            }
        }
    }

    public static Table Deserialize(Stream stream)
    {
        var offset = stream.Position;
            
        using (var br = new BinaryReader(stream, Encoding.UTF8, true))
        {
            var header = br.ReadBytes(3);

            if (header[0] != 'E'
                || header[1] != 'V'
                || header[2] != 'T')
            {
                throw new SerializationException("Invalid table header.");
            }

            try
            {
                var valueCount = br.ReadInt32();
                var table = new Table();

                for (var i = 0; i < valueCount; i++)
                {
                    var key = DynamicValueSerializer.Deserialize(stream);
                    var value = DynamicValueSerializer.Deserialize(stream);

                    table[key] = value;
                }

                var hasMetaTable = br.ReadBoolean();
                if (hasMetaTable)
                {
                    var metaTable = Deserialize(stream);
                    table.MetaTable = metaTable;
                }

                return table;
            }
            catch (Exception e)
            {
                throw new SerializationException(
                    $"Failed to deserialize the table at stream offset '{offset}'. Data may be corrupt.",
                    e
                );
            }
        }
    }
}