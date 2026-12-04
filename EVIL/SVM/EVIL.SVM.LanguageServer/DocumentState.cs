namespace EVIL.SVM.LanguageServer;

using System.Threading;

internal sealed class DocumentState
{
    private readonly Lock _lock = new();

    private long _generation;
    private bool _closed = true;
    private DocumentSnapshot? _snapshot;

    public SemaphoreSlim PublishLock { get; } = new(1, 1);

    public long Open(string uri, int version, string text)
    {
        lock (_lock)
        {
            _snapshot = new DocumentSnapshot(uri, version, text);
            _closed = false;
            return ++_generation;
        }
    }

    public long Change(int version, string text)
    {
        lock (_lock)
        {
            if (_closed || _snapshot is not { } snapshot || version < snapshot.Version)
            {
                return -1;
            }

            _snapshot = snapshot with { Version = version, Text = text };
            return ++_generation;
        }
    }

    public long Close()
    {
        lock (_lock)
        {
            _closed = true;
            _snapshot = null;
            return ++_generation;
        }
    }

    public bool TryGetSnapshot(out DocumentSnapshot? snapshot)
    {
        lock (_lock)
        {
            snapshot = _snapshot;
            return !_closed && snapshot is not null;
        }
    }

    public bool IsCurrent(long generation, int version)
    {
        lock (_lock)
        {
            return !_closed
                && _generation == generation
                && _snapshot?.Version == version;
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