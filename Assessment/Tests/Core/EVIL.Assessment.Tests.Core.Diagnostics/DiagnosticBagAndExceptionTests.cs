namespace EVIL.Assessment.Tests.Core.Diagnostics;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar;
using EVIL.Core.Lexical;
using NUnit.Framework;
using Shouldly;

public class DiagnosticBagAndExceptionTests
{
    [Test]
    public void Report_MixedDiagnostics_TracksCountsAndCanClear()
    {
        var bag = new DiagnosticBag();
        bag.HasErrors.ShouldBeFalse();
        bag.HasAnyMessages.ShouldBeFalse();

        bag.Report(CompilerDiagnostics.UnterminatedString.Create(new SourceLocation("a.vil", 1, 1)));
        bag.Report(CompilerDiagnostics.NoDefaultByArm.Create(new SourceLocation("a.vil", 5, 2)));
        bag.Report(CompilerDiagnostics.InternalCompilerError.Create(new SourceLocation("a.vil", 10, 1), "Crash"));

        bag.Count.ShouldBe(3);
        bag.ErrorCount.ShouldBe(2);
        bag.WarningCount.ShouldBe(1);
        bag.FatalCount.ShouldBe(1);
        bag.HasErrors.ShouldBeTrue();
        bag.HasAnyMessages.ShouldBeTrue();

        bag.Clear();
        bag.Count.ShouldBe(0);
        bag.HasErrors.ShouldBeFalse();
    }

    [Test]
    public void LexerException_WithSourceLocation_PreservesLocationValues()
    {
        var loc = new SourceLocation("script.vil", 7, 14);
        var exception = new LexerException("Invalid token", loc);

        exception.Location.Line.ShouldBe(7);
        exception.Location.Column.ShouldBe(14);
        exception.Location.FilePath.ShouldBe("script.vil");
        exception.Location.Line.ShouldBe(7);
        exception.Location.Column.ShouldBe(14);
    }

    [Test]
    public void ParserException_WithSourceLocation_PreservesLocationValues()
    {
        var loc = new SourceLocation("script.vil", 20, 8);
        var exception = new ParserException("Syntax error", loc);

        exception.Location.Line.ShouldBe(20);
        exception.Location.Column.ShouldBe(8);
        exception.Location.FilePath.ShouldBe("script.vil");
        exception.Location.Line.ShouldBe(20);
        exception.Location.Column.ShouldBe(8);
    }
}