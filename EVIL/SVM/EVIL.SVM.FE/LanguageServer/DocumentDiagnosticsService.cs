namespace EVIL.SVM.FE.LanguageServer;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;

internal sealed class DocumentDiagnosticsService
{
    private readonly ConcurrentDictionary<string, DocumentState> _documents = new(StringComparer.Ordinal);
    private readonly Lock _documentsLock = new();

    internal int TrackedDocumentCount => _documents.Count;

    public Task OpenAsync(
        string uri,
        int version,
        string text,
        Func<IReadOnlyList<Diagnostic>, Task> publish,
        CancellationToken cancellationToken = default)
    {
        DocumentState state;
        long generation;

        lock (_documentsLock)
        {
            state = _documents.GetOrAdd(uri, _ => new DocumentState());
            generation = state.Open(version);
        }
        
        return AnalyzeAndPublishAsync(
            uri,
            state,
            generation,
            version,
            text,
            publish,
            cancellationToken
        );
    }

    public Task ChangeAsync(
        string uri,
        int version,
        string text,
        Func<IReadOnlyList<Diagnostic>, Task> publish,
        CancellationToken cancellationToken = default)
    {
        DocumentState state;
        long generation;

        lock (_documentsLock)
        {
            if (!_documents.TryGetValue(uri, out var currentState))
            {
                return Task.CompletedTask;
            }

            state = currentState;
            generation = state.Change(version);
        }

        return generation < 0
            ? Task.CompletedTask
            : AnalyzeAndPublishAsync(
                uri,
                state,
                generation,
                version,
                text,
                publish,
                cancellationToken
            );
    }

    public async Task CloseAsync(
        string uri,
        Func<IReadOnlyList<Diagnostic>, Task> publish,
        CancellationToken cancellationToken = default)
    {
        DocumentState state;
        long generation;

        lock (_documentsLock)
        {
            state = _documents.GetOrAdd(
                uri,
                _ => new DocumentState()
            );
            generation = state.Close();
        }

        try
        {
            await state.PublishLock.WaitAsync(cancellationToken);

            try
            {
                if (state.IsClosed(generation))
                {
                    await publish([]);
                }
            }
            finally
            {
                state.PublishLock.Release();
            }
        }
        finally
        {
            lock (_documentsLock)
            {
                if (state.IsClosed(generation))
                {
                    _documents.TryRemove(
                        new KeyValuePair<string, DocumentState>(
                            uri,
                            state
                        )
                    );
                }
            }
        }
    }

    private async Task AnalyzeAndPublishAsync(
        string uri,
        DocumentState state,
        long generation,
        int version,
        string text,
        Func<IReadOnlyList<Diagnostic>, Task> publish,
        CancellationToken cancellationToken)
    {
        var diagnostics = EvilDiagnosticMapper.Analyze(text, uri);

        await state.PublishLock.WaitAsync(cancellationToken);
        
        try
        {
            if (state.IsCurrent(generation, version))
            {
                await publish(diagnostics);
            }
        }
        finally
        {
            state.PublishLock.Release();
        }
    }
}