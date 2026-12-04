namespace EVIL.Assessment.Tests.Core.Diagnostics;

using EVIL.Core.Diagnostics;
using EVIL.Core.Diagnostics.Formatters;
using NUnit.Framework;
using Shouldly;

public class DiagnosticValueTests
{
    [Test]
    public void SourceLocation_Formatting_WithAllFields()
    {
        var loc = new SourceLocation("test.vil", 10, 5, 10, 15, 100, 10);

        loc.FilePath.ShouldBe("test.vil");
        loc.Line.ShouldBe(10);
        loc.Column.ShouldBe(5);
        loc.EndLine.ShouldBe(10);
        loc.EndColumn.ShouldBe(15);
        loc.Offset.ShouldBe(100);
        loc.Length.ShouldBe(10);
        loc.IsSpan.ShouldBeTrue();
        loc.HasLocation.ShouldBeTrue();
        loc.ToString().ShouldBe("test.vil(10,5)");
    }

    [Test]
    public void SourceLocation_Formatting_WithoutFile()
    {
        var loc = new SourceLocation(null, 42, 7);
        loc.HasLocation.ShouldBeTrue();
        loc.IsSpan.ShouldBeFalse();
        loc.ToString().ShouldBe("(42,7)");
    }

    [Test]
    public void SourceLocation_None_HasNoLocationAndFormatsAsEmpty()
    {
        SourceLocation.None.HasLocation.ShouldBeFalse();
        SourceLocation.None.ToString().ShouldBe(string.Empty);
    }

    [Test]
    public void Create_WithDescriptorAndArguments_FormatsDiagnosticMessage()
    {
        var descriptor = CompilerDiagnostics.DuplicateSymbolInScope;
        var loc = new SourceLocation("main.vil", 12, 4);
        var diag = descriptor.Create(loc, "myVar", "local variable", 5, 2);

        diag.Id.ShouldBe("EV2001");
        diag.Severity.ShouldBe(DiagnosticSeverity.Error);
        diag.Location.ShouldBe(loc);
        diag.Message.ShouldBe("The symbol 'myVar' already exists in this scope and is a local variable (previously defined on line 5, column 2).");
        diag.ToString().ShouldBe("main.vil(12,4): error EV2001: The symbol 'myVar' already exists in this scope and is a local variable (previously defined on line 5, column 2).");
    }

    [Test]
    public void Format_WithEndCoordinatesAndNoLength_UnderlinesVisibleSpan()
    {
        var descriptor = new DiagnosticDescriptor(
            "EV9003",
            "Test diagnostic",
            "Test message",
            DiagnosticCategory.Syntax,
            DiagnosticSeverity.Warning);
        var diagnostic = descriptor.Create(new SourceLocation("test.vil", 1, 5, 1, 11));
        var formatter = new RichDiagnosticFormatter
        {
            UseColor = false,
            SourceProvider = _ => "val unused = 1;"
        };

        formatter.Format(diagnostic).ShouldContain("^^^^^^");
    }

    [Test]
    public void Format_WithMultilineSpan_UnderlinesVisibleFirstLine()
    {
        var descriptor = new DiagnosticDescriptor(
            "EV9005",
            "Test diagnostic",
            "Test message",
            DiagnosticCategory.Syntax,
            DiagnosticSeverity.Warning);
        var diagnostic = descriptor.Create(new SourceLocation("test.vil", 1, 3, 2, 2));
        var formatter = new RichDiagnosticFormatter
        {
            UseColor = false,
            SourceProvider = _ => "abcdef\nghij"
        };

        formatter.Format(diagnostic).ShouldContain("^^^^");
    }

    [Test]
    public void ToString_WithRelatedLocations_IncludesRelatedMessage()
    {
        var descriptor = CompilerDiagnostics.DuplicateSymbolInScope;
        var primaryLoc = new SourceLocation("main.vil", 15, 9);
        var originalLoc = new SourceLocation("main.vil", 10, 9);

        var diag = new Diagnostic(
            descriptor,
            primaryLoc,
            DiagnosticSeverity.Error,
            "Duplicate symbol 'foo'",
            null,
            [new RelatedLocation(originalLoc, "Previously declared here")]
        );

        var output = diag.ToString();
        output.ShouldContain("main.vil(15,9): error EV2001: Duplicate symbol 'foo'");
        output.ShouldContain("-> main.vil(10,9): Previously declared here");
    }

}
