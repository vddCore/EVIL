namespace EVIL.Assessment.Tests.SVM.FE;

using EVIL.Core.Lexical;
using EVIL.SVM.FE.REPL.SyntaxHighlighting;
using Shouldly;

[TestFixture]
public class SyntaxHighlighterTests
{
    [Test]
    public void Render_WithCustomTokenStyleRule_UsesConfiguredColor()
    {
        var highlighter = new SyntaxHighlighter();
        var customStyle = new TokenStyle("CustomKeyword");
        highlighter.TokenStyleColors[customStyle] = "\u001b[95m";
        highlighter.AddTokenStyleRule(token => token.Type == TokenType.If, customStyle);

        var rendered = highlighter.Render("if", 0, 2);

        rendered.ShouldBe("\u001b[95mif\u001b[0m");
    }

    [Test]
    public void Render_AfterStyleColorChange_UsesUpdatedBuiltInColor()
    {
        var highlighter = new SyntaxHighlighter();
        highlighter.TokenStyleColors[TokenStyle.Keyword] = "\u001b[91m";

        var rendered = highlighter.Render("if", 0, 2);

        rendered.ShouldBe("\u001b[91mif\u001b[0m");
    }

    [Test]
    public void Render_WithIndentedSource_PreservesTokenLocations()
    {
        const string source = "6\n  7";

        var rendered = new SyntaxHighlighter().Render(source, 0, source.Length);

        rendered.ShouldBe("\u001b[36m6\u001b[0m\n  \u001b[36m7\u001b[0m");
    }

    [Test]
    public void Render_InterpolatedExpressionsAsCode_UsesExpressionTokenColors()
    {
        const string source = "\"value ${1 + 2}\"";
        var rendered = new SyntaxHighlighter().Render(source, 0, source.Length);

        rendered.ShouldContain("\u001b[32m\"value ");
        rendered.ShouldContain("\u001b[36m1");
        rendered.ShouldContain("\u001b[33m+");
    }
}