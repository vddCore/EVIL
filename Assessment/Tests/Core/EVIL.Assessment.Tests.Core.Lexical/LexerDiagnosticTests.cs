namespace EVIL.Assessment.Tests.Core.Lexical;

using EVIL.Core.Diagnostics;
using EVIL.Core.Lexical;
using Shouldly;

public class LexerDiagnosticTests : LexerTestBase
{
    [Test]
    public void UnexpectedCharacter_WithoutDiagnosticSink_ThrowsLexerException()
    {
        var exception = Assert.Throws<LexerException>(() => _lexer.LoadSource("\u00A7"));

        exception.Message.ShouldBe("Unexpected token '\u00A7'");
        exception.Location.ShouldBe(new SourceLocation(null, 1, 1, 1, 2, 0, 1));
    }

    [Test]
    public void LoadSource_UnexpectedCharacter_ReportsDiagnosticToSink()
    {
        var diagnostics = new DiagnosticBag();
        _lexer = new Lexer(diagnostics, "input.evil");

        _lexer.LoadSource("\u00A7");

        diagnostics.Count.ShouldBe(1);
        diagnostics.HasErrors.ShouldBeTrue();

        var diagnostic = diagnostics.Diagnostics[0];
        diagnostic.Id.ShouldBe("EV0102");
        diagnostic.Message.ShouldBe("Character '\u00A7' was unexpected at this time.");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Error);
        diagnostic.Location.ShouldBe(new SourceLocation("input.evil", 1, 1, 1, 2, 0, 1));
    }

    [Test]
    public void LoadSource_EmptyHexadecimalLiteral_ReportsErrorAndReturnsSafeToken()
    {
        var diagnostics = new DiagnosticBag();
        _lexer = new Lexer(diagnostics, "input.evil");

        _lexer.LoadSource("0x");

        diagnostics.Count.ShouldBe(1);
        diagnostics.Diagnostics[0].Id.ShouldBe("EV0101");
        diagnostics.Diagnostics[0].Message.ShouldBe("Malformed numeric constant '0x'.");
        CurrentToken.Type.ShouldBe(TokenType.HexInteger);
        CurrentToken.Value.ShouldBe("0");
    }

    [Test]
    public void EmptyHexadecimalLiteral_WithoutDiagnosticSink_ThrowsLexerException()
    {
        var exception = Assert.Throws<LexerException>(() => _lexer.LoadSource("0x"));

        exception.ShouldNotBeNull();
    }

    [TestCase("1e")]
    [TestCase("1e+")]
    public void LoadSource_MalformedExponent_ReportsErrorAndReturnsSafeToken(string source)
    {
        var diagnostics = new DiagnosticBag();
        _lexer = new Lexer(diagnostics, "input.evil");

        _lexer.LoadSource(source);

        diagnostics.Count.ShouldBe(1);
        diagnostics.Diagnostics[0].Id.ShouldBe("EV0101");
        CurrentToken.Type.ShouldBe(TokenType.Number);
        CurrentToken.Value.ShouldBe("0");
    }

    [TestCase("1e")]
    [TestCase("1e+")]
    public void MalformedExponent_WithoutDiagnosticSink_ThrowsLexerException(string source)
    {
        var exception = Assert.Throws<LexerException>(() => _lexer.LoadSource(source));

        exception.ShouldNotBeNull();
        exception.Message.ShouldBe("Malformed exponent.");
    }

    [Test]
    public void LoadSource_UnterminatedBlockComment_ReportsDiagnosticAtCommentStart()
    {
        var diagnostics = new DiagnosticBag();
        _lexer = new Lexer(diagnostics, "input.evil");

        _lexer.LoadSource("/* unterminated");

        diagnostics.Count.ShouldBe(1);
        var diagnostic = diagnostics.Diagnostics[0];
        diagnostic.Id.ShouldBe("EV0104");
        diagnostic.Message.ShouldBe("Unterminated block comment.");
        diagnostic.Location.FilePath.ShouldBe("input.evil");
        diagnostic.Location.Line.ShouldBe(1);
        diagnostic.Location.Column.ShouldBe(1);
    }

    [Test]
    public void UnterminatedBlockComment_WithoutDiagnosticSink_ThrowsLexerException()
    {
        var exception = Assert.Throws<LexerException>(() => _lexer.LoadSource("/* unterminated"));

        exception.ShouldNotBeNull();
        exception.Location.Line.ShouldBe(1);
        exception.Location.Column.ShouldBe(1);
    }
}