namespace EVIL.SVM.LanguageServer;

using System;
using System.Collections.Generic;
using System.Threading;

internal sealed class EvilDocumentStore
{
    private readonly Dictionary<string, DocumentState> _documents = new(StringComparer.Ordinal);
    private readonly Lock _documentsLock = new();

    internal int TrackedDocumentCount
    {
        get
        {
            lock (_documentsLock)
            {
                return _documents.Count;
            }
        }
    }

    internal DocumentState Open(string uri, int version, string text, out long generation)
    {
        lock (_documentsLock)
        {
            if (!_documents.TryGetValue(uri, out var state))
            {
                state = new DocumentState();
                _documents.Add(uri, state);
            }

            generation = state.Open(uri, version, text);
            return state;
        }
    }

    internal bool TryChange(
        string uri,
        int version,
        string text,
        out DocumentState? state,
        out long generation)
    {
        lock (_documentsLock)
        {
            if (!_documents.TryGetValue(uri, out state))
            {
                generation = -1;
                return false;
            }

            generation = state.Change(version, text);
            if (generation >= 0)
            {
                return true;
            }

            state = null;
            return false;
        }
    }

    internal DocumentState Close(string uri, out long generation)
    {
        lock (_documentsLock)
        {
            if (!_documents.TryGetValue(uri, out var state))
            {
                state = new DocumentState();
                _documents.Add(uri, state);
            }

            generation = state.Close();
            return state;
        }
    }

    internal bool TryGetSnapshot(string uri, out DocumentSnapshot? snapshot)
    {
        lock (_documentsLock)
        {
            if (_documents.TryGetValue(uri, out var state))
            {
                return state.TryGetSnapshot(out snapshot);
            }

            snapshot = null;
            return false;
        }
    }

    internal bool RemoveClosed(string uri, DocumentState state, long generation)
    {
        lock (_documentsLock)
        {
            if (!state.IsClosed(generation)
                || !_documents.TryGetValue(uri, out var currentState)
                || !ReferenceEquals(currentState, state))
            {
                return false;
            }

            return _documents.Remove(uri);
        }
    }
}