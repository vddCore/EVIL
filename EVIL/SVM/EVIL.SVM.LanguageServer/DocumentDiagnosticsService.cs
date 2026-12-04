namespace EVIL.SVM.LanguageServer;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;

internal sealed class DocumentDiagnosticsService
{
    private readonly EvilDocumentStore _documentStore;

    internal int TrackedDocumentCount => _documentStore.TrackedDocumentCount;

    public DocumentDiagnosticsService(EvilDocumentStore documentStore)
    {
        _documentStore = documentStore;
    }

    public Task OpenAsync(
        string uri,
        int version,
        string text,
        Func<IReadOnlyList<Diagnostic>, Task> publish,
        CancellationToken cancellationToken = default)
    {
        var state = _documentStore.Open(
            uri,
            version, text,
            out var generation
        );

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
        if (!_documentStore.TryChange(uri, version, text, out var state, out var generation)
            || state is null)
        {
            return Task.CompletedTask;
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

    public async Task CloseAsync(
        string uri,
        Func<IReadOnlyList<Diagnostic>, Task> publish,
        CancellationToken cancellationToken = default)
    {
        var state = _documentStore.Close(uri, out var generation);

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
            _documentStore.RemoveClosed(uri, state, generation);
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