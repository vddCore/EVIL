namespace EVIL.Assessment.Tests.SVM.LSP;

using EVIL.Core.Diagnostics;
using EVIL.SVM.LanguageServer;
using Microsoft.Extensions.DependencyInjection;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using Shouldly;
using DiagnosticSeverity = EVIL.Core.Diagnostics.DiagnosticSeverity;
using LspDiagnostic = OmniSharp.Extensions.LanguageServer.Protocol.Models.Diagnostic;
using LspDiagnosticSeverity = OmniSharp.Extensions.LanguageServer.Protocol.Models.DiagnosticSeverity;
using LspDiagnosticCode = OmniSharp.Extensions.LanguageServer.Protocol.Models.DiagnosticCode;

[TestFixture]
public class LanguageServerTests
{
    [Test]
    public void Analyze_ReportsParserDiagnosticsForInvalidSource()
    {
        var diagnostics = EvilDiagnosticMapper.Analyze("val x = ;", "file:///test.vil");

        diagnostics.ShouldNotBeEmpty();
        diagnostics.ShouldContain(diagnostic => diagnostic.Severity == LspDiagnosticSeverity.Error);
        diagnostics[0].Range.Start.Line.ShouldBeGreaterThanOrEqualTo(0);
        diagnostics[0].Range.Start.Character.ShouldBeGreaterThanOrEqualTo(0);
    }

    [Test]
    public void Analyze_RunsDefaultAnalyzersForValidSource()
    {
        var diagnostics = EvilDiagnosticMapper.Analyze("val _y = by 1 { 1 -> \"a\", 2 -> \"b\" };", "file:///test.vil");

        diagnostics.ShouldContain(diagnostic => diagnostic.Code.HasValue && diagnostic.Code.Value.Equals((LspDiagnosticCode)"EV8002"));
        diagnostics.ShouldContain(diagnostic => diagnostic.Severity == LspDiagnosticSeverity.Warning);
    }

    [Test]
    public void Analyze_UsesProvidedBuiltInsInsteadOfDefaultNames()
    {
        const string customGlobalSource = "val _port = CUSTOM.port;";
        const string defaultGlobalSource = "val _port = math.port;";

        var configuredCustom = EvilDiagnosticMapper.Analyze(
            customGlobalSource,
            "file:///test.vil",
            ["CUSTOM"]
        );
        var omittedCustom = EvilDiagnosticMapper.Analyze(
            customGlobalSource,
            "file:///test.vil",
            ["OTHER"]
        );
        var replacedDefault = EvilDiagnosticMapper.Analyze(
            defaultGlobalSource,
            "file:///test.vil",
            ["CUSTOM"]
        );

        configuredCustom.ShouldNotContain(diagnostic => diagnostic.Code.HasValue
            && diagnostic.Code.Value.Equals((LspDiagnosticCode)"EV8014"));
        omittedCustom.ShouldContain(diagnostic => diagnostic.Code.HasValue
            && diagnostic.Code.Value.Equals((LspDiagnosticCode)"EV8014"));
        replacedDefault.ShouldContain(diagnostic => diagnostic.Code.HasValue
            && diagnostic.Code.Value.Equals((LspDiagnosticCode)"EV8014"));
    }

    [Test]
    public void Analyze_MapsUnusedVariableToEntireIdentifier()
    {
        const string source = "val unusedName = 1;";
        var diagnostics = EvilDiagnosticMapper.Analyze(source, "file:///test.vil");
        var diagnostic = diagnostics.Single(d => d.Code.HasValue && d.Code.Value.Equals((LspDiagnosticCode)"EV8003"));

        diagnostic.Range.Start.ShouldBe(new Position(0, 4));
        diagnostic.Range.End.ShouldBe(new Position(0, 14));
    }

    [Test]
    public void Analyze_MissingTokenAtEndOfDocumentMapsToZeroWidthPosition()
    {
        const string source = "val item =";
        var diagnostics = EvilDiagnosticMapper.Analyze(source, "file:///test.vil");
        var diagnostic = diagnostics.First(d => d.Severity == LspDiagnosticSeverity.Error);
        var eof = new Position(0, source.Length);

        diagnostic.Range.Start.ShouldBe(eof);
        diagnostic.Range.End.ShouldBe(eof);
    }

    [Test]
    public void Map_ConvertsOneBasedCoordinatesAndClampsSpansToDocument()
    {
        var descriptor = new DiagnosticDescriptor(
            "EV9000",
            "Test diagnostic",
            "Test message",
            DiagnosticCategory.Syntax,
            DiagnosticSeverity.Warning);
        var sourceDiagnostic = descriptor.Create(
            new SourceLocation("test.vil", 2, 3, 2, 20, Offset: 0, Length: 1)
        );

        var mapped = EvilDiagnosticMapper.Map(sourceDiagnostic, "ab\n12345\n");

        mapped.Range.Start.ShouldBe(new Position(1, 2));
        mapped.Range.End.ShouldBe(new Position(1, 5));
        mapped.Severity.ShouldBe(LspDiagnosticSeverity.Warning);
        mapped.Message.ShouldBe("Test message");
    }

    [Test]
    public void Map_UsesLengthOnlyRangeAcrossCrLfInput()
    {
        var descriptor = new DiagnosticDescriptor(
            "EV9001",
            "Test diagnostic",
            "Test message",
            DiagnosticCategory.Syntax,
            DiagnosticSeverity.Warning);
        var sourceDiagnostic = descriptor.Create(new SourceLocation("test.vil", 1, 2, Length: 4));

        var mapped = EvilDiagnosticMapper.Map(sourceDiagnostic, "ab\r\ncdef");

        mapped.Range.Start.ShouldBe(new Position(0, 1));
        mapped.Range.End.ShouldBe(new Position(1, 1));
    }

    [Test]
    public void Map_PointOnlyLocationRemainsZeroWidth()
    {
        var descriptor = new DiagnosticDescriptor(
            "EV9002",
            "Test diagnostic",
            "Test message",
            DiagnosticCategory.Syntax,
            DiagnosticSeverity.Warning);
        var sourceDiagnostic = descriptor.Create(new SourceLocation("test.vil", 2, 3));

        var mapped = EvilDiagnosticMapper.Map(sourceDiagnostic, "ab\n12345");

        mapped.Range.Start.ShouldBe(new Position(1, 2));
        mapped.Range.End.ShouldBe(mapped.Range.Start);
    }

    [Test]
    public void Map_ClampsLengthOnlyRangeToEmptyAndShortDocuments()
    {
        var descriptor = new DiagnosticDescriptor(
            "EV9004",
            "Test diagnostic",
            "Test message",
            DiagnosticCategory.Syntax,
            DiagnosticSeverity.Warning);
        var sourceDiagnostic = descriptor.Create(new SourceLocation("test.vil", 1, 2, Offset: 1, Length: 100));

        var mapped = EvilDiagnosticMapper.Map(sourceDiagnostic, "abc");
        mapped.Range.Start.ShouldBe(new Position(0, 1));
        mapped.Range.End.ShouldBe(new Position(0, 3));

        var emptyDocument = EvilDiagnosticMapper.Map(sourceDiagnostic, string.Empty);
        emptyDocument.Range.Start.ShouldBe(new Position(0, 0));
        emptyDocument.Range.End.ShouldBe(new Position(0, 0));
    }

    [Test]
    public async Task DocumentDiagnosticsService_PublishesChangesAndClearsOnClose()
    {
        const string uri = "file:///test.vil";
        var documentStore = new EvilDocumentStore();
        var service = new DocumentDiagnosticsService(documentStore);
        var published = new List<IReadOnlyList<LspDiagnostic>>();
        Task Publish(IReadOnlyList<LspDiagnostic> diagnostics)
        {
            published.Add(diagnostics);
            return Task.CompletedTask;
        }

        await service.OpenAsync(uri, 1, "val x = ;", Publish);
        documentStore.TryGetSnapshot(uri, out var opened).ShouldBeTrue();
        opened.ShouldNotBeNull();
        opened.Version.ShouldBe(1);
        opened.Text.ShouldBe("val x = ;");

        const string changedText = "val _y = by 1 { 1 -> \"a\", 2 -> \"b\" };";
        await service.ChangeAsync(uri, 2, changedText, Publish);
        documentStore.TryGetSnapshot(uri, out var changed).ShouldBeTrue();
        changed.ShouldNotBeNull();
        changed.Version.ShouldBe(2);
        changed.Text.ShouldBe(changedText);

        await service.CloseAsync(uri, Publish);
        documentStore.TryGetSnapshot(uri, out _).ShouldBeFalse();

        published.Count.ShouldBe(3);
        published[0].ShouldNotBeEmpty();
        published[1].ShouldContain(diagnostic => diagnostic.Code.HasValue && diagnostic.Code.Value.Equals((LspDiagnosticCode)"EV8002"));
        published[2].ShouldBeEmpty();
    }

    [Test]
    public async Task DocumentDiagnosticsService_DoesNotPublishSupersededVersionAfterCurrentResult()
    {
        var service = new DocumentDiagnosticsService(new EvilDocumentStore());
        var published = new List<IReadOnlyList<LspDiagnostic>>();
        var firstPublishStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirstPublish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var publishCount = 0;

        async Task Publish(IReadOnlyList<LspDiagnostic> diagnostics)
        {
            if (Interlocked.Increment(ref publishCount) == 1)
            {
                firstPublishStarted.SetResult();
                await releaseFirstPublish.Task;
            }

            published.Add(diagnostics);
        }

        var first = service.OpenAsync("file:///test.vil", 1, "val _y = by 1 { 1 -> \"a\", 2 -> \"b\" };", Publish);
        await firstPublishStarted.Task;
        var latest = service.ChangeAsync("file:///test.vil", 2, "val _y = by 1 { 1 -> \"a\", else: \"b\" };", Publish);
        releaseFirstPublish.SetResult();

        await Task.WhenAll(first, latest);

        published.Count.ShouldBe(2);
        published[^1].ShouldBeEmpty();
    }

    [Test]
    public async Task DocumentDiagnosticsService_CancelledCloseRemovesDocumentState()
    {
        const string uri = "file:///cancelled-close.vil";
        var service = new DocumentDiagnosticsService(new EvilDocumentStore());
        var publishStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releasePublish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task PublishOpen(IReadOnlyList<LspDiagnostic> _)
        {
            publishStarted.SetResult();
            await releasePublish.Task;
        }

        var openTask = service.OpenAsync(uri, 1, "val x = 1;", PublishOpen);
        await publishStarted.Task;

        using var cancellation = new CancellationTokenSource();
        var closeTask = service.CloseAsync(uri, _ => Task.CompletedTask, cancellation.Token);
        cancellation.Cancel();

        Assert.ThrowsAsync<OperationCanceledException>(async () => await closeTask);
        service.TrackedDocumentCount.ShouldBe(0);

        releasePublish.SetResult();
        await openTask;
    }

    [Test]
    public async Task DocumentDiagnosticsService_PublishFailureRemovesClosedDocumentState()
    {
        const string uri = "file:///failed-close.vil";
        var service = new DocumentDiagnosticsService(new EvilDocumentStore());
        await service.OpenAsync(uri, 1, "val x = 1;", _ => Task.CompletedTask);

        Assert.ThrowsAsync<InvalidOperationException>(async () => await service.CloseAsync(
            uri,
            _ => Task.FromException(new InvalidOperationException("Publication failed."))
        ));

        service.TrackedDocumentCount.ShouldBe(0);
    }

    [Test]
    public async Task DocumentDiagnosticsService_CloseDoesNotRemoveReopenedGeneration()
    {
        const string uri = "file:///reopened-during-close.vil";
        var service = new DocumentDiagnosticsService(new EvilDocumentStore());
        var closePublishStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseClosePublish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task PublishClose(IReadOnlyList<LspDiagnostic> _)
        {
            closePublishStarted.SetResult();
            await releaseClosePublish.Task;
        }

        var closeTask = service.CloseAsync(uri, PublishClose);
        await closePublishStarted.Task;
        var openTask = service.OpenAsync(uri, 1, "val x = 1;", _ => Task.CompletedTask);

        releaseClosePublish.SetResult();
        await Task.WhenAll(closeTask, openTask);

        service.TrackedDocumentCount.ShouldBe(1);
    }

    [Test]
    public async Task ConfigureServices_RegistersSharedServicesAndConfiguredBuiltIns()
    {
        var services = new ServiceCollection();
        EvilLanguageServer.ConfigureServices(services, ["CUSTOM"]);

        using var provider = services.BuildServiceProvider();
        var documentStore = provider.GetRequiredService<EvilDocumentStore>();
        var diagnostics = provider.GetRequiredService<DocumentDiagnosticsService>();
        var published = new List<IReadOnlyList<LspDiagnostic>>();

        provider.GetRequiredService<EvilDocumentStore>().ShouldBeSameAs(documentStore);
        provider.GetRequiredService<DocumentDiagnosticsService>().ShouldBeSameAs(diagnostics);

        await diagnostics.OpenAsync(
            "file:///injected-document.vil",
            1,
            "val _port = CUSTOM.port;",
            values =>
            {
                published.Add(values);
                return Task.CompletedTask;
            }
        );

        documentStore.TryGetSnapshot("file:///injected-document.vil", out var snapshot).ShouldBeTrue();
        snapshot.ShouldNotBeNull();
        snapshot.Text.ShouldBe("val _port = CUSTOM.port;");
        published.Single().ShouldNotContain(diagnostic => diagnostic.Code.HasValue
            && diagnostic.Code.Value.Equals((LspDiagnosticCode)"EV8014"));
    }

}