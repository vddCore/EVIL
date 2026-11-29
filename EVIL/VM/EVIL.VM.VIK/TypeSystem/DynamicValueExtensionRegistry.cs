namespace EVIL.VM.VIK.TypeSystem;

using System;
using System.Collections.Concurrent;

public static class DynamicValueExtensionRegistry
{
    private static readonly ConcurrentDictionary<Type, Func<object, IDynamicValueExtension>> Factories = new();

    public static void Register<T>(Func<T, IDynamicValueExtension> factory)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(factory);

        if (!Factories.TryAdd(typeof(T), value => factory((T)value)))
        {
            throw new InvalidOperationException(
                $"A dynamic value extension factory for '{typeof(T).FullName}' is already registered."
            );
        }
    }

    internal static bool TryCreate(object? value, out IDynamicValueExtension? extension)
    {
        if (value != null && Factories.TryGetValue(value.GetType(), out var factory))
        {
            extension = factory(value);
            return true;
        }

        extension = null;
        return false;
    }
}