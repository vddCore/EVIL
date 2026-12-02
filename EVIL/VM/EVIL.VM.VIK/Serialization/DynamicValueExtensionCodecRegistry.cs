namespace EVIL.VM.VIK.Serialization;

using System;
using System.Collections.Concurrent;
using EVIL.VM.VIK.TypeSystem;

public static class DynamicValueExtensionCodecRegistry
{
    private static readonly ConcurrentDictionary<string, IDynamicValueExtensionCodec> Codecs = new(
        StringComparer.Ordinal
    );

    public static void Register(IDynamicValueExtensionCodec codec)
    {
        ArgumentNullException.ThrowIfNull(codec);
        
        DynamicValueExtensionIdValidator.Validate(
            codec.ExtensionId,
            nameof(codec)
        );

        if (!Codecs.TryAdd(codec.ExtensionId, codec))
        {
            throw new InvalidOperationException(
                $"A dynamic value codec for extension '{codec.ExtensionId}' is already registered."
            );
        }
    }

    public static bool TryGet(string extensionId, out IDynamicValueExtensionCodec? codec)
        => Codecs.TryGetValue(extensionId, out codec);

    public static IDynamicValueExtensionCodec GetRequired(string extensionId)
    {
        return TryGet(extensionId, out var codec)
            ? codec!
            : throw new InvalidOperationException(
                $"No dynamic value codec is registered for extension '{extensionId}'."
            );
    }
}