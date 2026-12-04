namespace EVIL.Assessment.Tests.Core.Grammar;

using System.Globalization;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar;
using EVIL.Core.Grammar.AST.Constants;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class DecimalLiteralParserTests : ParserTestBase
{
    [TestCase("1.25", 1.25)]
    [TestCase("1.25e2", 125)]
    public void Parse_DecimalLiteral_IsIndependentOfCurrentCulture(string source, double expected)
    {
        var originalCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

            var constant = _parser.ParseExpression(source).ShouldBeOfType<NumberConstant>();

            constant.Value.ShouldBe(expected);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [TestCase("1e")]
    [TestCase("1e+")]
    public void Parse_MalformedExponentWithDiagnostics_UsesLexerDiagnosticAndSafeToken(string source)
    {
        var diagnostics = new DiagnosticBag();
        var parser = new Parser(diagnostics);

        Assert.DoesNotThrow(() => parser.Parse($"val value = {source};"));

        diagnostics.ErrorCount.ShouldBe(1);
        diagnostics.Diagnostics[0].Id.ShouldBe("EV0101");
    }
}