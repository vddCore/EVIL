namespace EVIL.SVM.FE.LanguageServer;

using System.Threading;

internal sealed class DocumentState
{
    private readonly Lock _lock = new();

    private long _generation;
    private int _version;
    private bool _closed = true;

    public SemaphoreSlim PublishLock { get; } = new(1, 1);

    public long Open(int version)
    {
        lock (_lock)
        {
            _version = version;
            _closed = false;
            return ++_generation;
        }
    }

    public long Change(int version)
    {
        lock (_lock)
        {
            if (_closed || version < _version)
            {
                return -1;
            }

            _version = version;
            return ++_generation;
        }
    }

    public long Close()
    {
        lock (_lock)
        {
            _closed = true;
            return ++_generation;
        }
    }

    public bool IsCurrent(long generation, int version)
    {
        lock (_lock)
        {
            return !_closed
                && _generation == generation
                && _version == version;
        }
    }

    public bool IsClosed(long generation)
    {
        lock (_lock)
        {
            return _closed
                && _generation == generation;
        }
    }
}