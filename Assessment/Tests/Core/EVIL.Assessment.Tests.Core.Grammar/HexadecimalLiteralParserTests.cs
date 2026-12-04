namespace EVIL.Assessment.Tests.Core.Grammar;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar;
using EVIL.Core.Grammar.AST.Constants;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class HexadecimalLiteralParserTests : ParserTestBase
{
    [Test]
    public void Parse_EmptyHexadecimalLiteralWithDiagnostics_DoesNotLeakFormatException()
    {
        var diagnostics = new DiagnosticBag();
        var parser = new Parser(diagnostics);

        Assert.DoesNotThrow(() => parser.Parse("val value = 0x;"));

        diagnostics.ErrorCount.ShouldBe(1);
        diagnostics.Diagnostics[0].Id.ShouldBe("EV0101");
    }

    [Test]
    public void Parse_MaximumSignedLongHexadecimalLiteral_PreservesValue()
    {
        var constant = _parser.ParseExpression("0x7FFFFFFFFFFFFFFF").ShouldBeOfType<NumberConstant>();

        constant.Value.ShouldBe((double)long.MaxValue);
    }

    [Test]
    public void Parse_OverRangeHexadecimalLiteralWithDiagnostics_ReportsSyntaxError()
    {
        var diagnostics = new DiagnosticBag();
        var parser = new Parser(diagnostics, "input.evil");

        Assert.DoesNotThrow(() => parser.Parse("val value = 0x10000000000000000;"));

        diagnostics.ErrorCount.ShouldBe(1);
        diagnostics.Diagnostics[0].Id.ShouldBe("EV1000");
        diagnostics.Diagnostics[0].Location.FilePath.ShouldBe("input.evil");
        diagnostics.Diagnostics[0].Location.Column.ShouldBe(13);
    }

    [Test]
    public void Parse_OverRangeHexadecimalLiteralWithoutDiagnostics_ThrowsParserException()
    {
        var exception = Assert.Throws<ParserException>(
            () => new Parser().Parse("val value = 0x10000000000000000;")
        );

        exception.ShouldNotBeNull();
        exception.Message.ShouldContain("outside the supported range");
        exception.Location.Column.ShouldBe(13);
    }
}