namespace EVIL.Assessment.Tests.Core.Grammar;

using EVIL.Core.Grammar;
using EVIL.Core.Grammar.AST.Statements;
using NUnit.Framework;
using Shouldly;

public class ParserSourceRangeTests : ParserTestBase
{
    [Test]
    public void Parse_UnexpectedToken_SpansTokenLocation()
    {
        var exception = Should.Throw<ParserException>(() => BuildProgramTree("val = 1;"));

        exception.Location.ShouldBe(new(null, 1, 5, 1, 6, 4, 1));
    }

    [Test]
    public void Parse_MissingEndOfInputToken_UsesZeroWidthLocation()
    {
        var source = "val item =";
        var exception = Should.Throw<ParserException>(() => BuildProgramTree(source));

        exception.IsIncomplete.ShouldBeTrue();
        exception.Location.ShouldBe(new(null, 1, source.Length + 1, 1, source.Length + 1, source.Length, 0));
    }

    [Test]
    public void Parse_IdentifierNode_PreservesIdentifierExtent()
    {
        var program = BuildProgramTree("val longName = 1;");
        var declaration = (ValStatement)program.Statements[0];
        var declarator = (IdentifierValDeclarator)declaration.Declarators[0];

        declarator.Identifier.Location.ShouldBe(new(null, 1, 5, 1, 13, 4, 8));
    }

    [Test]
    public void Parse_ConstantNode_PreservesTokenExtent()
    {
        var program = BuildProgramTree("val longName = 1234;");
        var declaration = (ValStatement)program.Statements[0];
        var declarator = (IdentifierValDeclarator)declaration.Declarators[0];

        declarator.Initializer!.Location.ShouldBe(new(null, 1, 16, 1, 20, 15, 4));
    }

    [Test]
    public void Parse_InvocationNode_IncludesArgumentDelimitersInLocation()
    {
        const string source = "val _result = foo(1);";
        var program = BuildProgramTree(source);
        var declaration = (ValStatement)program.Statements[0];
        var declarator = (IdentifierValDeclarator)declaration.Declarators[0];
        var openingParenthesis = source.IndexOf('(');
        var closingParenthesis = source.IndexOf(')');

        declarator.Initializer!.Location.ShouldBe(new(
            null,
            1,
            openingParenthesis + 1,
            1,
            closingParenthesis + 2,
            openingParenthesis,
            closingParenthesis - openingParenthesis + 1
        ));
    }

    [Test]
    public void Parse_BlockNodeWithCrLf_PreservesDelimiterExtent()
    {
        var program = BuildProgramTree("{\r\n}");
        var block = (BlockStatement)program.Statements[0];

        block.Location.ShouldBe(new(null, 1, 1, 2, 2, 0, 4));
    }
}