namespace EVIL.SVM.LanguageServer;

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using OmniSharp.Extensions.LanguageServer.Protocol;
using OmniSharp.Extensions.LanguageServer.Protocol.Client.Capabilities;
using OmniSharp.Extensions.LanguageServer.Protocol.Document;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using OmniSharp.Extensions.LanguageServer.Protocol.Server;
using OmniSharp.Extensions.LanguageServer.Protocol.Server.Capabilities;

internal sealed class EvilTextDocumentSyncHandler : TextDocumentSyncHandlerBase
{
    private readonly ILanguageServerFacade _languageServer;
    private readonly DocumentDiagnosticsService _documentDiagnostics;

    public EvilTextDocumentSyncHandler(
        ILanguageServerFacade languageServer,
        DocumentDiagnosticsService documentDiagnostics)
    {
        _languageServer = languageServer;
        _documentDiagnostics = documentDiagnostics;
    }

    public override TextDocumentAttributes GetTextDocumentAttributes(DocumentUri uri)
        => new(uri, "evil");

    protected override TextDocumentSyncRegistrationOptions CreateRegistrationOptions(
        TextSynchronizationCapability capability,
        ClientCapabilities clientCapabilities)
    {
        return new TextDocumentSyncRegistrationOptions
        {
            DocumentSelector = new TextDocumentSelector(
                new TextDocumentFilter { Language = "evil" }
            ),
            Change = TextDocumentSyncKind.Full
        };
    }

    public override async Task<Unit> Handle(DidOpenTextDocumentParams notification, CancellationToken cancellationToken)
    {
        var document = notification.TextDocument;
        
        await _documentDiagnostics.OpenAsync(
            document.Uri.ToString(),
            document.Version ?? 0,
            document.Text,
            diagnostics => PublishDiagnosticsAsync(
                document.Uri,
                diagnostics
            ),
            cancellationToken
        );

        return Unit.Value;
    }

    public override async Task<Unit> Handle(DidChangeTextDocumentParams notification, CancellationToken cancellationToken)
    {
        var document = notification.TextDocument;
        
        var text = notification.ContentChanges
                               .LastOrDefault()?
                               .Text ?? string.Empty;
        
        await _documentDiagnostics.ChangeAsync(
            document.Uri.ToString(),
            document.Version ?? 0,
            text,
            diagnostics => PublishDiagnosticsAsync(
                document.Uri,
                diagnostics
            ),
            cancellationToken
        );

        return Unit.Value;
    }

    public override async Task<Unit> Handle(DidCloseTextDocumentParams notification, CancellationToken cancellationToken)
    {
        var uri = notification.TextDocument.Uri;
        
        await _documentDiagnostics.CloseAsync(
            uri.ToString(),
            diagnostics => PublishDiagnosticsAsync(
                uri,
                diagnostics
            ),
            cancellationToken
        );

        return Unit.Value;
    }

    public override Task<Unit> Handle(DidSaveTextDocumentParams notification, CancellationToken cancellationToken)
        => Task.FromResult(Unit.Value);

    private Task PublishDiagnosticsAsync(DocumentUri uri, IReadOnlyList<Diagnostic> diagnostics)
    {
        _languageServer.TextDocument.PublishDiagnostics(new PublishDiagnosticsParams
        {
            Uri = uri,
            Diagnostics = new Container<Diagnostic>(diagnostics)
        });
        
        return Task.CompletedTask;
    }
}