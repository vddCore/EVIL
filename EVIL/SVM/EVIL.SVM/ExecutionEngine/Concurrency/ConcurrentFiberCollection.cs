namespace EVIL.SVM.ExecutionEngine.Concurrency;

using EVIL.VM.VIK.Concurrency;

public sealed class ConcurrentFiberCollection(int initialCapacity = 16)
    : FiberRegistry<Fiber>(initialCapacity)
{
}
