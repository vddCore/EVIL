namespace EVIL.Assessment.Tests.Core.Grammar;

using EVIL.Core.Grammar;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Statements;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class TypedErrorParserTests : ParserTestBase
{
    [TestCase("error<NetworkFailure>", false, false)]
    [TestCase("error<NetworkFailure>(\"service unavailable\")", true, false)]
    [TestCase("error<NetworkFailure> { retryable: true }", false, true)]
    [TestCase("error<NetworkFailure>(\"service unavailable\") { retryable: true }", true, true)]
    public void Parse_TypedErrorConstruction_StoresOptionalTypeMessageAndUserData(
        string source,
        bool hasMessage,
        bool hasUserData)
    {
        var expression = ParseErrorExpression(source);

        expression.TypeIdentifier!.Name.ShouldBe("NetworkFailure");
        (expression.ImplicitMessageConstant != null).ShouldBe(hasMessage);
        (expression.UserDataTable != null).ShouldBe(hasUserData);
    }

    [TestCase("error(\"legacy message\")")]
    [TestCase("error(\"legacy message\") { code: 7 }")]
    [TestCase("error { code: 7 }")]
    public void Parse_UntypedErrorConstruction_PreservesExistingForms(string source)
    {
        ParseErrorExpression(source).TypeIdentifier.ShouldBeNull();
    }

    [Test]
    public void Parse_FilteredCatch_StoresExceptionAndTypeIdentifiers()
    {
        var statement = ParseTryStatement("try {} catch (e if NetworkFailure) {}");

        statement.HandlerExceptionLocal!.Name.ShouldBe("e");
        statement.HandlerExceptionTypeIdentifier!.Name.ShouldBe("NetworkFailure");
    }

    [TestCase("try {} catch (e) {}", "e")]
    [TestCase("try {} catch {}", null)]
    public void Parse_UnfilteredCatch_PreservesExistingForms(string source, string? identifier)
    {
        var statement = ParseTryStatement(source);

        (statement.HandlerExceptionLocal?.Name).ShouldBe(identifier);
        statement.HandlerExceptionTypeIdentifier.ShouldBeNull();
    }

    [TestCase("Alpha")]
    [TestCase("z9")]
    public void Parse_TypeIdentifiers_AcceptsAsciiLettersAndDigits(string identifier)
    {
        ParseErrorExpression($"error<{identifier}>")
            .TypeIdentifier!.Name.ShouldBe(identifier);

        ParseTryStatement($"try {{}} catch (e if {identifier}) {{}}")
            .HandlerExceptionTypeIdentifier!.Name.ShouldBe(identifier);
    }

    [TestCase("_NetworkFailure")]
    [TestCase("Network_Failure")]
    [TestCase("1NetworkFailure")]
    [TestCase("Náme")]
    public void Parse_InvalidErrorTypeIdentifiers_ThrowsParserException(string identifier)
    {
        Should.Throw<ParserException>(
            () => BuildProgramTree($"error<{identifier}>;")
        );

        Should.Throw<ParserException>(
            () => BuildProgramTree($"try {{}} catch (e if {identifier}) {{}}")
        );
    }

    private ErrorExpression ParseErrorExpression(string source)
    {
        var program = BuildProgramTree($"{source};");
        var statement = program.Statements[0].ShouldBeOfType<ExpressionStatement>();

        return statement.Expression.ShouldBeOfType<ErrorExpression>();
    }

    private TryStatement ParseTryStatement(string source)
    {
        var program = BuildProgramTree(source);

        return program.Statements[0].ShouldBeOfType<TryStatement>();
    }
}