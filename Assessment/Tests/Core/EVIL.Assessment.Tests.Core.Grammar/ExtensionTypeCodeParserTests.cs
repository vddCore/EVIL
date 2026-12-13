namespace EVIL.Assessment.Tests.Core.Grammar;

using EVIL.Core.Grammar;
using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Grammar.AST.Statements;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class ExtensionTypeCodeParserTests : ParserTestBase
{
    [Test]
    public void Parse_ExtensionTypeCode_ProducesTypeCodeConstant()
    {
        var program = BuildProgramTree("Extension;");
        var statement = program.Statements[0].ShouldBeOfType<ExpressionStatement>();

        statement.Expression.ShouldBeOfType<TypeCodeConstant>()
                 .Value.ShouldBe(DynamicValueTypeCode.Extension);
    }

    [TestCase("value is Extension", false)]
    [TestCase("value !is Extension", true)]
    public void Parse_ExtensionTypeCodeInTypeCheck_PreservesTypeAndInversion(string source, bool invert)
    {
        var program = BuildProgramTree($"{source};");
        var statement = program.Statements[0].ShouldBeOfType<ExpressionStatement>();
        var expression = statement.Expression.ShouldBeOfType<IsExpression>();

        expression.Type.Value.ShouldBe(DynamicValueTypeCode.Extension);
        expression.Invert.ShouldBe(invert);
        expression.ManagedTypeName.ShouldBeNull();
    }

    [TestCase("value is Extension<SomeExtensionName>", false)]
    [TestCase("value !is Extension<SomeExtensionName>", true)]
    public void Parse_NamedExtensionTypeChecks_ResolvesReferenceAndInversion(string source, bool invert)
    {
        var program = BuildProgramTree($"{source};");
        var statement = program.Statements[0].ShouldBeOfType<ExpressionStatement>();
        var expression = statement.Expression.ShouldBeOfType<IsExpression>();

        expression.Type.Value.ShouldBe(DynamicValueTypeCode.Extension);
        expression.Invert.ShouldBe(invert);
        expression.ExtensionTypeReference!.Name.ShouldBe("SomeExtensionName");
        expression.ManagedTypeName.ShouldBeNull();
    }

    [TestCase("value is NativeObject 'vendor.extension'", DynamicValueTypeCode.NativeObject)]
    public void Parse_NativeObjectStringTypeCheck_PreservesManagedTypeName(
        string source,
        DynamicValueTypeCode type)
    {
        var program = BuildProgramTree($"{source};");
        var statement = program.Statements[0].ShouldBeOfType<ExpressionStatement>();
        var expression = statement.Expression.ShouldBeOfType<IsExpression>();

        expression.Type.Value.ShouldBe(type);
        expression.ManagedTypeName!.Value.ShouldBe("vendor.extension");
    }

    [Test]
    public void Parse_NamedTypeCheckForNonExtensionType_ThrowsParserException()
    {
        Should.Throw<ParserException>(
            () => BuildProgramTree("value is Number 'vendor.extension';")
        );
    }

    [Test]
    public void Parse_NamedExtensionTypeOf_ProducesExtensionTypeReference()
    {
        var program = BuildProgramTree("typeof(Extension<SomeExtensionName>);");
        var statement = program.Statements[0].ShouldBeOfType<ExpressionStatement>();
        var expression = statement.Expression.ShouldBeOfType<TypeOfExpression>();

        expression.Target.ShouldBeOfType<ExtensionTypeNode>()
            .Name.ShouldBe("SomeExtensionName");
    }

    [TestCase("value is Extension 'LegacyName'")]
    [TestCase("value is Extension<'LegacyName'>")]
    [TestCase("value is Extension<Name_With_Underscore>")]
    [TestCase("value is Extension<Name.With.Dot>")]
    [TestCase("value is Extension<1Name>")]
    [TestCase("value is Extension<Náme>")]
    [TestCase("typeof(Extension<'LegacyName'>)")]
    public void Parse_InvalidExtensionTypeNames_ThrowsParserException(string source)
    {
        Should.Throw<ParserException>(() => BuildProgramTree($"{source};"));
    }
}