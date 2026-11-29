namespace EVIL.VM.VIK.Concurrency;

using System.Collections.Generic;

public readonly record struct FiberReadyEntry<TFiber>(long Turn, int Id, TFiber Fiber);

public sealed class FiberReadyQueue<TFiber>
{
    private readonly PriorityQueue<FiberReadyEntry<TFiber>, (long Turn, int Id)> _queue = new();
    private long _nextTurn;

    public int Count => _queue.Count;

    public void Enqueue(int id, TFiber fiber)
    {
        var entry = new FiberReadyEntry<TFiber>(_nextTurn, id, fiber);
        _queue.Enqueue(entry, (entry.Turn, entry.Id));
    }

    public FiberReadyEntry<TFiber> Dequeue()
        => _queue.Dequeue();

    public void AdvanceTurn()
        => _nextTurn++;

    public void Clear()
        => _queue.Clear();
}