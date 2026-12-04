namespace EVIL.Assessment.Tests.Core.Grammar;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar;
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
}