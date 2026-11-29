namespace EVIL.VM.VIK.Concurrency;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

public class FiberRegistry<TFiber>(int initialCapacity = 16)
    where TFiber : class, IFiberRuntime
{
    private int _nextId;

    public ConcurrentDictionary<int, TFiber> ConcurrentEntries { get; } = new(
        Environment.ProcessorCount,
        initialCapacity
    );

    public int Count => ConcurrentEntries.Count;
    public IReadOnlyDictionary<int, TFiber> Entries => ConcurrentEntries;

    public int Add(TFiber fiber)
    {
        ArgumentNullException.ThrowIfNull(fiber);

        var id = Interlocked.Increment(ref _nextId);
        fiber.RegistrationId = id;
        ConcurrentEntries.TryAdd(id, fiber);

        return id;
    }

    public bool Remove(int id)
        => ConcurrentEntries.TryRemove(id, out _);

    public bool Contains(int id, TFiber fiber)
        => ConcurrentEntries.TryGetValue(id, out var registeredFiber)
           && ReferenceEquals(registeredFiber, fiber);

    public void RemoveFinished(int id, TFiber fiber)
    {
        if ((fiber.State is FiberState.Finished or FiberState.Crashed)
            && !fiber.ImmuneToCollection)
        {
            Remove(id);
        }
    }

    public void RemoveFinished()
    {
        foreach (var (id, fiber) in ConcurrentEntries)
        {
            RemoveFinished(id, fiber);
        }
    }

    public void Clear()
        => ConcurrentEntries.Clear();

    public TFiber[] ToArray()
        => [..ConcurrentEntries.OrderBy(entry => entry.Key).Select(entry => entry.Value)];
}