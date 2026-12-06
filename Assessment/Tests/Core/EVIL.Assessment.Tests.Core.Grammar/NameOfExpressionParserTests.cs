namespace EVIL.Assessment.Tests.Core.Grammar;

using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Statements;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class NameOfExpressionParserTests : ParserTestBase
{
    [Test]
    public void Parse_NameOfIdentifier_StoresRootAndName()
    {
        var program = BuildProgramTree("nameof(symbol);");
        var statement = program.Statements[0].ShouldBeOfType<ExpressionStatement>();
        var expression = statement.Expression.ShouldBeOfType<NameOfExpression>();

        expression.RootName.ShouldBe("symbol");
        expression.Name.ShouldBe("symbol");
        expression.SuppressWarning.ShouldBeFalse();
    }

    [Test]
    public void Parse_NameOfMemberChain_StoresFinalMemberName()
    {
        var program = BuildProgramTree("nameof(symbol.index.thing);");
        var statement = program.Statements[0].ShouldBeOfType<ExpressionStatement>();
        var expression = statement.Expression.ShouldBeOfType<NameOfExpression>();

        expression.RootName.ShouldBe("symbol");
        expression.Name.ShouldBe("thing");
    }

    [Test]
    public void Parse_NameOfWithSuppression_StoresSuppressionFlag()
    {
        var program = BuildProgramTree("nameof!(missing);");
        var statement = program.Statements[0].ShouldBeOfType<ExpressionStatement>();
        var expression = statement.Expression.ShouldBeOfType<NameOfExpression>();

        expression.RootName.ShouldBe("missing");
        expression.Name.ShouldBe("missing");
        expression.SuppressWarning.ShouldBeTrue();
    }
}