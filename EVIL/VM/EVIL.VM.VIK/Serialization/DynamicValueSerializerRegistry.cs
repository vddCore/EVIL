namespace EVIL.VM.VIK.Serialization;

using System;
using System.Threading;

public static class DynamicValueSerializerRegistry
{
    private static IDynamicValueSerializer? _serializer;

    public static void Register(IDynamicValueSerializer serializer)
    {
        ArgumentNullException.ThrowIfNull(serializer);

        if (Interlocked.CompareExchange(ref _serializer, serializer, null) != null)
        {
            throw new InvalidOperationException("A default dynamic value serializer is already registered.");
        }
    }

    public static IDynamicValueSerializer GetRequired()
        => Volatile.Read(ref _serializer)
           ?? throw new InvalidOperationException("No default dynamic value serializer is registered.");
}