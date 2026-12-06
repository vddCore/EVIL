namespace EVIL.Assessment.Tests.Core.Grammar;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar;
using EVIL.Core.Grammar.AST.Statements;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class UseStatementParserTests : ParserTestBase
{
    [TestCase("use \"module.name\" as module;", "module.name", "module")]
    [TestCase("use './relative/path.vil' as library;", "./relative/path.vil", "library")]
    public void Parse_UseStatement_PreservesSpecifierAndAlias(
        string source,
        string expectedSpecifier,
        string expectedAlias)
    {
        var statement = BuildProgramTree(source).Statements[0]
            .ShouldBeOfType<UseStatement>();

        statement.Specifier.ShouldBe(expectedSpecifier);
        statement.Alias!.Name.ShouldBe(expectedAlias);
    }

    [Test]
    public void Parse_UseStatementWithoutAlias_PreservesSpecifier()
    {
        var statement = BuildProgramTree("use \"module.name\";").Statements[0]
            .ShouldBeOfType<UseStatement>();

        statement.Specifier.ShouldBe("module.name");
        statement.Alias.ShouldBeNull();
    }

    [Test]
    public void Parse_UseStatementsAtProgramStart_AllowsFollowingStatements()
    {
        var program = BuildProgramTree(
            "use \"first.module\" as first; " +
            "use \"second.module\" as second; " +
            "val value = 1;"
        );

        program.Statements.Count.ShouldBe(3);
        program.Statements[0].ShouldBeOfType<UseStatement>();
        program.Statements[1].ShouldBeOfType<UseStatement>();
    }

    [TestCase("use module.name as module;")]
    [TestCase("use \"module.name\" module;")]
    [TestCase("use \"module.name\" as ;")]
    [TestCase("use \"module.name\" as module")]
    [TestCase("use \"module.${name}\" as module;")]
    public void Parse_InvalidUseStatement_ThrowsParserException(string source)
    {
        Should.Throw<ParserException>(() => BuildProgramTree(source));
    }

    [Test]
    public void Parse_UseAfterOrdinaryStatement_ThrowsParserException()
    {
        Should.Throw<ParserException>(
            () => BuildProgramTree("val value = 1; use \"module.name\" as module;")
        );
    }

    [Test]
    public void Parse_NestedUseStatement_ThrowsParserException()
    {
        Should.Throw<ParserException>(
            () => BuildProgramTree("fn function { use \"module.name\" as module; }")
        );
    }

    [Test]
    public void Parse_UseAfterOrdinaryStatementWithDiagnostics_ReportsSyntaxError()
    {
        var diagnostics = new DiagnosticBag();
        var parser = new Parser(diagnostics);

        _ = parser.Parse("val value = 1; use \"module.name\" as module;");

        diagnostics.ErrorCount.ShouldBe(1);
    }
}