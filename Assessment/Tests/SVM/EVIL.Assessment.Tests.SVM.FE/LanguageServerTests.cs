namespace EVIL.Assessment.Tests.SVM.FE;

using EVIL.Core.Diagnostics;
using EVIL.SVM.FE.LanguageServer;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using Shouldly;
using LspDiagnostic = OmniSharp.Extensions.LanguageServer.Protocol.Models.Diagnostic;
using LspDiagnosticSeverity = OmniSharp.Extensions.LanguageServer.Protocol.Models.DiagnosticSeverity;
using LspDiagnosticCode = OmniSharp.Extensions.LanguageServer.Protocol.Models.DiagnosticCode;
using SourceDiagnosticSeverity = EVIL.Core.Diagnostics.DiagnosticSeverity;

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
    public void Map_ConvertsOneBasedCoordinatesAndClampsSpansToDocument()
    {
        var descriptor = new DiagnosticDescriptor(
            "EV9000",
            "Test diagnostic",
            "Test message",
            DiagnosticCategory.Syntax,
            SourceDiagnosticSeverity.Warning);
        var sourceDiagnostic = descriptor.Create(new SourceLocation("test.vil", 2, 3, 2, 20));

        var mapped = EvilDiagnosticMapper.Map(sourceDiagnostic, "ab\n12345\n");

        mapped.Range.Start.ShouldBe(new Position(1, 2));
        mapped.Range.End.ShouldBe(new Position(1, 5));
        mapped.Severity.ShouldBe(LspDiagnosticSeverity.Warning);
        mapped.Message.ShouldBe("Test message");
    }

    [Test]
    public async Task DocumentDiagnosticsService_PublishesChangesAndClearsOnClose()
    {
        var service = new DocumentDiagnosticsService();
        var published = new List<IReadOnlyList<LspDiagnostic>>();
        Task Publish(IReadOnlyList<LspDiagnostic> diagnostics)
        {
            published.Add(diagnostics);
            return Task.CompletedTask;
        }

        await service.OpenAsync("file:///test.vil", 1, "val x = ;", Publish);
        await service.ChangeAsync("file:///test.vil", 2, "val _y = by 1 { 1 -> \"a\", 2 -> \"b\" };", Publish);
        await service.CloseAsync("file:///test.vil", Publish);

        published.Count.ShouldBe(3);
        published[0].ShouldNotBeEmpty();
        published[1].ShouldContain(diagnostic => diagnostic.Code.HasValue && diagnostic.Code.Value.Equals((LspDiagnosticCode)"EV8002"));
        published[2].ShouldBeEmpty();
    }

    [Test]
    public async Task DocumentDiagnosticsService_DoesNotPublishSupersededVersionAfterCurrentResult()
    {
        var service = new DocumentDiagnosticsService();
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
}