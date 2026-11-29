namespace EVIL.VM.VIK.Serialization;

using System.IO;
using EVIL.VM.VIK.TypeSystem;

public interface IDynamicValueExtensionCodec
{
    string ExtensionId { get; }
    void Serialize(IDynamicValueExtension extension, Stream stream);
    IDynamicValueExtension Deserialize(Stream stream);
}