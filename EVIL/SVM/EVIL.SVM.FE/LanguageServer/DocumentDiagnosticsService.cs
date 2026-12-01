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

    public Task OpenAsync(
        string uri,
        int version,
        string text,
        Func<IReadOnlyList<Diagnostic>, Task> publish,
        CancellationToken cancellationToken = default)
    {
        var state = _documents.GetOrAdd(uri, _ => new DocumentState());
        var generation = state.Open(version);
        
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
        if (!_documents.TryGetValue(uri, out var state))
        {
            return Task.CompletedTask;
        }

        var generation = state.Change(version);
        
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
        var state = _documents.GetOrAdd(
            uri,
            _ => new DocumentState()
        );
        
        var generation = state.Close();

        await state.PublishLock.WaitAsync(
            cancellationToken
        );
        
        try
        {
            if (state.IsClosed(generation))
            {
                await publish([]);
                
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
        finally
        {
            state.PublishLock.Release();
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