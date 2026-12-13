namespace EVIL.Assessment.Tests.Core.Grammar;

using System.Linq;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Grammar.AST.Statements;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class TableSpreadParserTests : ParserTestBase
{
    [Test]
    public void Parse_SafeTableSpread_ProducesNilTolerantSpreadExpression()
    {
        var program = BuildProgramTree("val t = { ...?opts };");
        var stmt = program.Statements[0].ShouldBeOfType<ValStatement>();
        var table = stmt.Definitions.Values.First()!.ShouldBeOfType<TableExpression>();

        table.Keyed.ShouldBeTrue();
        table.Initializers.Count.ShouldBe(1);

        var spread = table.Initializers[0].ShouldBeOfType<TableSpreadExpression>();
        spread.IsNilTolerant.ShouldBeTrue();
        spread.Target.ShouldBeOfType<SymbolReferenceExpression>().Identifier.ShouldBe("opts");
    }

    [Test]
    public void Parse_StrictTableSpread_ProducesNonTolerantSpreadExpression()
    {
        var program = BuildProgramTree("val t = { ...opts };");
        var stmt = program.Statements[0].ShouldBeOfType<ValStatement>();
        var table = stmt.Definitions.Values.First()!.ShouldBeOfType<TableExpression>();

        table.Keyed.ShouldBeTrue();
        table.Initializers.Count.ShouldBe(1);

        var spread = table.Initializers[0].ShouldBeOfType<TableSpreadExpression>();
        spread.IsNilTolerant.ShouldBeFalse();
        spread.Target.ShouldBeOfType<SymbolReferenceExpression>().Identifier.ShouldBe("opts");
    }

    [Test]
    public void Parse_MixedSpreadAndProperties_PreservesInitializerOrder()
    {
        var program = BuildProgramTree("val t = { a: 1, ...?defaults, b: 2 };");
        var stmt = program.Statements[0].ShouldBeOfType<ValStatement>();
        var table = stmt.Definitions.Values.First()!.ShouldBeOfType<TableExpression>();

        table.Keyed.ShouldBeTrue();
        table.Initializers.Count.ShouldBe(3);

        table.Initializers[0].ShouldBeOfType<KeyValuePairNode>();
        var spread = table.Initializers[1].ShouldBeOfType<TableSpreadExpression>();
        spread.IsNilTolerant.ShouldBeTrue();
        spread.Target.ShouldBeOfType<SymbolReferenceExpression>().Identifier.ShouldBe("defaults");
        table.Initializers[2].ShouldBeOfType<KeyValuePairNode>();
    }

    [Test]
    public void Parse_SpreadInWithExpression_ProducesSpreadInitializer()
    {
        var program = BuildProgramTree("val t = base with { ...?extra, active: true };");
        var stmt = program.Statements[0].ShouldBeOfType<ValStatement>();
        var withExpr = stmt.Definitions.Values.First()!.ShouldBeOfType<WithExpression>();

        withExpr.TableExpansionExpression.Keyed.ShouldBeTrue();
        withExpr.TableExpansionExpression.Initializers.Count.ShouldBe(2);

        var spread = withExpr.TableExpansionExpression.Initializers[0].ShouldBeOfType<TableSpreadExpression>();
        spread.IsNilTolerant.ShouldBeTrue();
        spread.Target.ShouldBeOfType<SymbolReferenceExpression>().Identifier.ShouldBe("extra");
        withExpr.TableExpansionExpression.Initializers[1].ShouldBeOfType<KeyValuePairNode>();
    }
}
    