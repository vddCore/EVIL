namespace EVIL.Assessment.Tests.Core.Analysis;

using System.Collections.Generic;
using System.Linq;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar;
using EVIL.Core.Analysis;
using EVIL.Core.Analysis.Analyzers;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Grammar.AST.Statements;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class AnalysisTests
{
    private static (ProgramNode Program, DiagnosticBag Bag) ParseAndAnalyze(
        string source,
        params IDiagnosticAnalyzer[] analyzers)
    {
        return ParseAndAnalyze(source, null, analyzers);
    }

    private static (ProgramNode Program, DiagnosticBag Bag) ParseAndAnalyze(
        string source,
        IEnumerable<string>? builtInSymbols,
        params IDiagnosticAnalyzer[] analyzers)
    {
        var parserBag = new DiagnosticBag();
        var parser = new Parser(parserBag, "test.vil");
        var program = parser.Parse(source);

        var driver = new AnalyzerDriver(analyzers, builtInSymbols);
        var analysisBag = new DiagnosticBag();
        driver.Analyze(program, "test.vil", analysisBag);

        return (program, analysisBag);
    }

    [Test]
    public void GlobalSymbolResolver_WithConfiguredBuiltIns_UsesConfigurationWithoutChangingDefaults()
    {
        var configuredResolver = new GlobalSymbolResolver(["CUSTOM"]);
        var defaultResolver = new GlobalSymbolResolver();

        configuredResolver.IsKnownNonNilSingleton("CUSTOM").ShouldBeTrue();
        configuredResolver.IsDynamicAmbientGlobal("CUSTOM").ShouldBeFalse();
        configuredResolver.IsKnownNonNilSingleton("math").ShouldBeFalse();
        configuredResolver.IsDynamicAmbientGlobal("math").ShouldBeTrue();

        defaultResolver.IsKnownNonNilSingleton("math").ShouldBeTrue();
        defaultResolver.IsDynamicAmbientGlobal("CUSTOM").ShouldBeTrue();
    }

    [Test]
    public void GlobalSymbolResolver_WithAliasedUse_RecognizesImportedSymbol()
    {
        var program = new Parser().Parse("use \"module\" as imported; val _value = imported;");
        var resolver = new GlobalSymbolResolver();
        resolver.IndexProgram(program);

        resolver.IsDynamicAmbientGlobal("imported").ShouldBeFalse();
        resolver.IsDynamicAmbientGlobal("imported", program).ShouldBeFalse();
        GlobalSymbolResolver.IsInLexicalScope("imported", program).ShouldBeTrue();
        resolver.IsGuaranteedSafe(new SymbolReferenceExpression("imported")).ShouldBeTrue();
        resolver.IsDeclaredTopLevelVariable("imported").ShouldBeFalse();
    }

    [Test]
    public void GlobalSymbolResolver_WithUnaliasedUse_DoesNotDeclareImportedSymbol()
    {
        var program = new Parser().Parse("use \"module\";");
        var resolver = new GlobalSymbolResolver();
        resolver.IndexProgram(program);

        resolver.IsDynamicAmbientGlobal("module").ShouldBeTrue();
        GlobalSymbolResolver.IsInLexicalScope("module", program).ShouldBeFalse();
        resolver.IsGuaranteedSafe(new SymbolReferenceExpression("module")).ShouldBeFalse();
    }

    [Test]
    public void GlobalSymbolResolver_ReindexingProgram_DoesNotRetainImportedAliases()
    {
        var parser = new Parser();
        var resolver = new GlobalSymbolResolver();
        resolver.IndexProgram(parser.Parse("use \"module\" as imported;"));

        var nextProgram = parser.Parse("val ordinary = nil;");
        resolver.IndexProgram(nextProgram);

        resolver.IsDynamicAmbientGlobal("imported").ShouldBeTrue();
        GlobalSymbolResolver.IsInLexicalScope("imported", nextProgram).ShouldBeFalse();
        resolver.IsGuaranteedSafe(new SymbolReferenceExpression("imported")).ShouldBeFalse();
        resolver.IsGuaranteedSafe(new SymbolReferenceExpression("ordinary")).ShouldBeFalse();
    }

    [Test]
    public void Analyze_WithConfiguredBuiltIns_UsesOnlyConfiguredAmbientSymbols()
    {
        var (_, configuredBag) = ParseAndAnalyze(
            "val _port = CUSTOM.port;",
            ["CUSTOM"],
            new UncheckedGlobalDereferenceAnalyzer()
        );
        var (_, omittedBag) = ParseAndAnalyze(
            "val _port = CUSTOM.port;",
            ["OTHER"],
            new UncheckedGlobalDereferenceAnalyzer()
        );

        configuredBag.Count.ShouldBe(0);
        omittedBag.Diagnostics.ShouldContain(diagnostic => diagnostic.Id == "EV8014");
    }

    [Test]
    public void NameOfUndefinedSymbolAnalyzer_ReportsEV8015_ForUnknownRoot()
    {
        var source = "val _name = nameof(missing.member);";
        var (_, bag) = ParseAndAnalyze(source, new NameOfUndefinedSymbolAnalyzer());

        bag.Count.ShouldBe(1);
        var diagnostic = bag.Diagnostics.Single();
        diagnostic.Id.ShouldBe("EV8015");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diagnostic.Location.Column.ShouldBe(source.IndexOf("missing") + 1);
    }

    [Test]
    public void NameOfUndefinedSymbolAnalyzer_NoWarning_WhenSuppressed()
    {
        var (_, bag) = ParseAndAnalyze(
            "val _name = nameof!(missing.member);",
            new NameOfUndefinedSymbolAnalyzer()
        );

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void NameOfUndefinedSymbolAnalyzer_NoWarning_ForDeclaredAndBuiltInNames()
    {
        var source = """
            val topLevelValue = 1;
            fn topLevelFunction() { }
            fn check(parameter) {
              val localValue = 2;
              val _names = [nameof(topLevelValue), nameof(topLevelFunction), nameof(parameter), nameof(localValue), nameof(math)];
            }
            """;
        var (_, bag) = ParseAndAnalyze(source, new NameOfUndefinedSymbolAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void NameOfUndefinedSymbolAnalyzer_NoWarning_ForAliasedUse()
    {
        var (_, bag) = ParseAndAnalyze(
            "use \"module\" as imported; val _name = nameof(imported.member);",
            new NameOfUndefinedSymbolAnalyzer()
        );

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void NameOfUndefinedSymbolAnalyzer_NoWarning_ForConfiguredAmbientName()
    {
        const string source = "val _name = nameof(CONFIG);";
        var parser = new Parser();
        var program = parser.Parse(source);
        var driver = new AnalyzerDriver([
            new NameOfUndefinedSymbolAnalyzer(),
            new ConfiguredAmbientGlobalAnalyzer(["CONFIG"])
        ]);
        var bag = new DiagnosticBag();

        driver.Analyze(program, "test.vil", bag);

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void NameOfUndefinedSymbolAnalyzer_DoesNotReportRuntimeDereferenceWarning()
    {
        var (_, bag) = ParseAndAnalyze(
            "val _name = nameof(CONFIG.port);",
            new UncheckedGlobalDereferenceAnalyzer()
        );

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void AnalyzerDriver_CreateDefault_IncludesAllSeventeenAnalyzers()
    {
        var driver = AnalyzerDriver.CreateDefault();
        driver.Analyzers.Count.ShouldBe(17);
        driver.Analyzers.ShouldContain(a => a is MissingByElseArmAnalyzer);
        driver.Analyzers.ShouldContain(a => a is RedundantSelfParameterAnalyzer);
        driver.Analyzers.ShouldContain(a => a is UnusedVariableAnalyzer);
        driver.Analyzers.ShouldContain(a => a is UnusedParameterAnalyzer);
        driver.Analyzers.ShouldContain(a => a is RedundantRwParameterAnalyzer);
        driver.Analyzers.ShouldContain(a => a is UnreachableCodeAnalyzer);
        driver.Analyzers.ShouldContain(a => a is CatchlessTryAnalyzer);
        driver.Analyzers.ShouldContain(a => a is TableDuplicateKeyAnalyzer);
        driver.Analyzers.ShouldContain(a => a is DangerousUnsafeDerefAfterElvisAnalyzer);
        driver.Analyzers.ShouldContain(a => a is RedundantSafeNavigationAnalyzer);
        driver.Analyzers.ShouldContain(a => a is InvalidConditionalAssignmentAnalyzer);
        driver.Analyzers.ShouldContain(a => a is RedundantNilCoalesceAnalyzer);
        driver.Analyzers.ShouldContain(a => a is UncheckedNilInvocationAnalyzer);
        driver.Analyzers.ShouldContain(a => a is NilComparisonTypeMismatchAnalyzer);
        driver.Analyzers.ShouldContain(a => a is NilBranchExhaustivenessAnalyzer);
        driver.Analyzers.ShouldContain(a => a is UncheckedGlobalDereferenceAnalyzer);
        driver.Analyzers.ShouldContain(a => a is NameOfUndefinedSymbolAnalyzer);
    }

    [Test]
    public void MissingByElseArmAnalyzer_ReportsEV8002_WhenElseMissing()
    {
        var source = "val _y = by 1 { 1 => \"a\", 2 => \"b\" };";
        var (_, bag) = ParseAndAnalyze(source, new MissingByElseArmAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8002");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        var byStart = source.IndexOf("by");
        var closingBrace = source.IndexOf('}');
        diag.Location.ShouldBe(new(
            "test.vil",
            1,
            byStart + 1,
            1,
            closingBrace + 2,
            byStart,
            closingBrace - byStart + 1
        ));
    }

    [Test]
    public void MissingByElseArmAnalyzer_NoWarning_WhenElsePresent()
    {
        var source = "val _y = by 1 { 1 => \"a\", else => \"b\" };";
        var (_, bag) = ParseAndAnalyze(source, new MissingByElseArmAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void RedundantSelfParameterAnalyzer_ReportsEV8001_WhenSelfExplicitInTargetedFn()
    {
        var source = "val _obj = {};\nloc fn _obj::action(self, x) { ret x; }";
        var (_, bag) = ParseAndAnalyze(source, new RedundantSelfParameterAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8001");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        var parameterListStart = source.IndexOf('(');
        var parameterListEnd = source.IndexOf(')');
        var functionLineStart = source.IndexOf('\n') + 1;
        diag.Location.ShouldBe(new(
            "test.vil",
            2,
            parameterListStart - functionLineStart + 1,
            2,
            parameterListEnd - functionLineStart + 2,
            parameterListStart,
            parameterListEnd - parameterListStart + 1
        ));
    }

    [Test]
    public void RedundantSelfParameterAnalyzer_NoWarning_WhenSelfNotExplicit()
    {
        var source = "val _obj = {};\nloc fn _obj::action(x) { ret x; }";
        var (_, bag) = ParseAndAnalyze(source, new RedundantSelfParameterAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void Analyze_WithUnusedRequiredAndOptionalParameters_ReportsBothDiagnostics()
    {
        var source = "loc fn parameters(required, optional = 1, used = 2) { ret used; }";
        var (_, bag) = ParseAndAnalyze(source, new UnusedParameterAnalyzer());

        bag.Count.ShouldBe(2);
        bag.Diagnostics.ShouldAllBe(d => d.Id == "EV8007");
        bag.Diagnostics.ShouldContain(d => d.Message.Contains("required function parameter 'required'"));
        bag.Diagnostics.ShouldContain(d => d.Message.Contains("optional function parameter 'optional'"));

        var required = bag.Diagnostics.Single(d => d.Message.Contains("'required'"));
        required.Location.ShouldBe(new("test.vil", 1, 19, 1, 27, 18, 8));
        var optional = bag.Diagnostics.Single(d => d.Message.Contains("'optional'"));
        optional.Location.ShouldBe(new("test.vil", 1, 29, 1, 37, 28, 8));
    }

    [Test]
    public void Analyze_WithUnderscorePrefixedParameters_DoesNotReportThem()
    {
        var source = "loc fn parameters(_required, _optional = 1) {}";
        var (_, bag) = ParseAndAnalyze(source, new UnusedParameterAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void Analyze_WithCapturedAndShadowedParameters_ReportsOnlyUnusedParameter()
    {
        var source = "loc fn outer(captured, shadowed) { " +
                     "loc fn nested() { ret captured; } " +
                     "val shadowed = 1; ret shadowed; }";
        var (_, bag) = ParseAndAnalyze(source, new UnusedParameterAnalyzer());

        bag.Count.ShouldBe(1);
        bag.Diagnostics.First().Message.ShouldContain("required function parameter 'shadowed'");
    }

    [Test]
    public void Analyze_WithReadOnlyRwParameter_ReportsRedundantRwModifier()
    {
        var source = "loc fn example(rw value) { ret value; }";
        var (_, bag) = ParseAndAnalyze(source, new RedundantRwParameterAnalyzer());

        bag.Count.ShouldBe(1);
        var diagnostic = bag.Diagnostics.First();
        diagnostic.Id.ShouldBe("EV8008");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diagnostic.Message.ShouldContain("remove it");
        diagnostic.Message.ShouldContain("'value'");
        diagnostic.Location.ShouldBe(new("test.vil", 1, 19, 1, 24, 18, 5));
    }

    [Test]
    public void Analyze_WithDirectWritesOrNonRwParameter_DoesNotReportRedundantRw()
    {
        var source = "loc fn assign(rw value) { value = 1; } " +
                     "loc fn compound(rw value) { value += 1; } " +
                     "loc fn increment(rw value) { value++; } " +
                     "loc fn decrement(rw value) { value--; } " +
                     "loc fn ordinary(value) { value = 1; }";
        var (_, bag) = ParseAndAnalyze(source, new RedundantRwParameterAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void Analyze_WithMutationThroughReferencedValue_ReportsRedundantRwModifier()
    {
        var source = "loc fn mutate(rw value) { value[0] = 1; }";
        var (_, bag) = ParseAndAnalyze(source, new RedundantRwParameterAnalyzer());

        bag.Count.ShouldBe(1);
        bag.Diagnostics.First().Id.ShouldBe("EV8008");
    }

    [Test]
    public void Analyze_WithCapturedParameterWrite_DoesNotReportRedundantRwModifier()
    {
        var source = "loc fn outer(rw value) { loc fn nested() { value = 1; } }";
        var (_, bag) = ParseAndAnalyze(source, new RedundantRwParameterAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void Analyze_WithMultipleScopedAnalyzers_MatchesIndividualDiagnosticResults()
    {
        var source = "loc fn analyze(required, optional = 1, rw readOnly, rw assigned) { " +
                     "val unused = 0; ret readOnly; assigned = 2; }";
        var (_, unusedVariables) = ParseAndAnalyze(source, new UnusedVariableAnalyzer());
        var (_, unusedParameters) = ParseAndAnalyze(source, new UnusedParameterAnalyzer());
        var (_, redundantRwParameters) = ParseAndAnalyze(source, new RedundantRwParameterAnalyzer());
        var (_, combined) = ParseAndAnalyze(
            source,
            new UnusedVariableAnalyzer(),
            new UnusedParameterAnalyzer(),
            new RedundantRwParameterAnalyzer()
        );

        var individualDiagnostics = unusedVariables.Diagnostics
            .Concat(unusedParameters.Diagnostics)
            .Concat(redundantRwParameters.Diagnostics)
            .Select(diagnostic => diagnostic.ToString())
            .OrderBy(message => message)
            .ToArray();
        var combinedDiagnostics = combined.Diagnostics
            .Select(diagnostic => diagnostic.ToString())
            .OrderBy(message => message)
            .ToArray();

        combinedDiagnostics.ShouldBe(individualDiagnostics);
    }

    [Test]
    public void Analyze_WithCapturedAndShadowedDeclarations_ResolvesScopedSymbols()
    {
        var analyzer = new ScopedSymbolAnalysisCaptureAnalyzer();
        ParseAndAnalyze(
            "loc fn outer(captured, shadowed) { " +
            "loc fn nested() { ret captured; } " +
            "val shadowed = 1; ret shadowed; }",
            analyzer
        );

        var symbols = analyzer.Analysis!.Symbols;
        var captured = symbols.Single(symbol => symbol.Name == "captured");
        var shadowedParameter = symbols.Single(symbol => symbol.Name == "shadowed" && symbol.IsParameter);
        var shadowedLocal = symbols.Single(symbol => symbol.Name == "shadowed" && !symbol.IsParameter);

        captured.IsReferenced.ShouldBeTrue();
        captured.IsCaptured.ShouldBeTrue();
        shadowedParameter.IsReferenced.ShouldBeFalse();
        shadowedLocal.IsReferenced.ShouldBeTrue();
    }

    [Test]
    public void Analyze_WithSymbolUsesAndCaptures_ExposesUseKindsLocationsAndMetadata()
    {
        var analyzer = new ScopedSymbolAnalysisCaptureAnalyzer();
        ParseAndAnalyze(
            "val root = 1; loc fn outer(value) { " +
            "val local = value; loc fn nested() { value += root; } value = local; }",
            analyzer
        );

        var symbols = analyzer.Analysis!.Symbols;
        var root = symbols.Single(symbol => symbol.Name == "root");
        var value = symbols.Single(symbol => symbol.Name == "value");
        var local = symbols.Single(symbol => symbol.Name == "local");

        root.IsCaptured.ShouldBeTrue();
        value.IsCaptured.ShouldBeTrue();
        local.IsCaptured.ShouldBeFalse();
        value.ReferenceCount.ShouldBe(3);
        value.ReadCount.ShouldBe(2);
        value.DirectWriteCount.ShouldBe(2);
        value.Uses.Select(use => use.Kind).ShouldBe([
            ScopedSymbolUseKind.Read,
            ScopedSymbolUseKind.ReadWrite,
            ScopedSymbolUseKind.Write
        ]);
        value.Uses.ShouldAllBe(
            use => use.Location.FilePath == "test.vil" &&
                   use.Location.Line == 1 &&
                   use.Location.Column > 0 &&
                   use.Location.EndColumn == use.Location.Column + "value".Length &&
                   use.Location.Length == "value".Length
        );

        var uses = value.Uses as IList<ScopedSymbolUseFact>;
        uses.ShouldNotBeNull();
        uses!.IsReadOnly.ShouldBeTrue();
    }

    [Test]
    public void Analyze_WithDirectAndIndirectWrites_TracksOnlyDirectWrites()
    {
        var analyzer = new ScopedSymbolAnalysisCaptureAnalyzer();
        ParseAndAnalyze(
            "loc fn mutations(rw assigned, rw indexed, rw incremented) { " +
            "assigned += 1; indexed[0] = 1; incremented++; }",
            analyzer
        );

        var symbols = analyzer.Analysis!.Symbols;
        var assigned = symbols.Single(symbol => symbol.Name == "assigned");
        assigned.IsDirectlyWritten.ShouldBeTrue();
        assigned.Uses.Single().Kind.ShouldBe(ScopedSymbolUseKind.ReadWrite);
        var indexed = symbols.Single(symbol => symbol.Name == "indexed");
        indexed.IsDirectlyWritten.ShouldBeFalse();
        indexed.Uses.Single().Kind.ShouldBe(ScopedSymbolUseKind.Read);
        var incremented = symbols.Single(symbol => symbol.Name == "incremented");
        incremented.IsDirectlyWritten.ShouldBeTrue();
        incremented.Uses.Single().Kind.ShouldBe(ScopedSymbolUseKind.ReadWrite);
    }

    [Test]
    public void Analyze_AcrossProgramActions_CachesScopedSymbolAnalysis()
    {
        var firstAnalyzer = new ScopedSymbolAnalysisCaptureAnalyzer();
        var secondAnalyzer = new ScopedSymbolAnalysisCaptureAnalyzer();
        ParseAndAnalyze("val value = 1;", firstAnalyzer, secondAnalyzer);

        firstAnalyzer.Analysis.ShouldNotBeNull();
        ReferenceEquals(firstAnalyzer.Analysis, secondAnalyzer.Analysis).ShouldBeTrue();
    }

    [Test]
    public void UnusedVariableAnalyzer_ReportsEV8003_WhenLocalNeverRead()
    {
        var source = "val unused = 42;\nval used = 100;\nret used;";
        var (_, bag) = ParseAndAnalyze(source, new UnusedVariableAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8003");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("'unused'");
        diag.Location.ShouldBe(new("test.vil", 1, 5, 1, 11, 4, 6));
    }

    [Test]
    public void Analyze_WithUnderscorePrefixedVariables_DoesNotReportUnusedVariables()
    {
        var source = "val _discard = 42;\nval _ = 100;";
        var (_, bag) = ParseAndAnalyze(source, new UnusedVariableAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void Analyze_WithIdentifierInInterpolatedString_MarksVariableAsUsed()
    {
        var source = "val name = \"Alice\";\nval greeting = $\"Hello, $name!\";\nret greeting;";
        var (_, bag) = ParseAndAnalyze(source, new UnusedVariableAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void Analyze_WithExpressionInInterpolatedString_MarksReferencedVariablesAsUsed()
    {
        var source = "val x = 10;\nval y = 20;\nval msg = $\"sum: ${x + y}\";\nret msg;";
        var (_, bag) = ParseAndAnalyze(source, new UnusedVariableAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void UnusedVariableAnalyzer_ReportsUnusedVariable_WhenNotInInterpolatedString()
    {
        var source = "val used = \"Alice\";\nval unused = 42;\nval msg = $\"Hello, $used\";\nret msg;";
        var (_, bag) = ParseAndAnalyze(source, new UnusedVariableAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8003");
        diag.Message.ShouldContain("'unused'");
    }

    [Test]
    public void Analyze_WithEscapedDollarInInterpolatedString_ReportsUnusedVariable()
    {
        var source = "val unused = 100;\nval msg = $\"Price is \\$unused\";\nret msg;";
        var (_, bag) = ParseAndAnalyze(source, new UnusedVariableAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8003");
        diag.Message.ShouldContain("'unused'");
    }

    [Test]
    public void Analyze_WithSelfInvocationTarget_MarksTargetAsUsed()
    {
        var source = "val t = {};\nt:func();";
        var (_, bag) = ParseAndAnalyze(source, new UnusedVariableAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void Analyze_WithTargetedFunctionPrimaryTarget_MarksTargetAsUsed()
    {
        var source = "val obj = {};\nloc fn obj::say_hi() {}";
        var (_, bag) = ParseAndAnalyze(source, new UnusedVariableAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void Analyze_WithSelfFunctionExpression_MarksReferencedVariableAsUsed()
    {
        var source = "val t = [1, 2];\nval _tbl = { __get: self::fn(k) -> t[k] };";
        var (_, bag) = ParseAndAnalyze(source, new UnusedVariableAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void Analyze_WithManagedTypeNameInIsExpression_MarksVariableAsUsed()
    {
        var source = "val type_name = \"System.String\";\nval _b = 123 is NativeObject \"${type_name}\";";
        var (_, bag) = ParseAndAnalyze(source, new UnusedVariableAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void UnreachableCodeAnalyzer_ReportsEV8004_AfterRetStatement()
    {
        var source = "fn foo() {\n  ret 1;\n  val _a = 2;\n}";
        var (_, bag) = ParseAndAnalyze(source, new UnreachableCodeAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8004");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("unreachable");
        diag.Message.ShouldContain("'ret'");
    }

    [Test]
    public void UnreachableCodeAnalyzer_ReportsEV8004_AfterThrowStatement()
    {
        var source = "fn foo() {\n  throw \"error\";\n  val _a = 2;\n}";
        var (_, bag) = ParseAndAnalyze(source, new UnreachableCodeAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8004");
        diag.Message.ShouldContain("'throw'");
    }

    [Test]
    public void CatchlessTryAnalyzer_ReportsEV8005_WhenCatchOmitted()
    {
        var source = "try {\n  val _x = 1;\n}";
        var (_, bag) = ParseAndAnalyze(source, new CatchlessTryAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8005");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Location.ShouldBe(new("test.vil", 1, 1, 3, 2, 0, 21));
        diag.Message.ShouldContain("try statement has no catch handler");
    }

    [Test]
    public void CatchlessTryAnalyzer_NoWarning_WhenCatchPresent()
    {
        var source = "try {\n  val _x = 1;\n} catch (e) {\n  ret 0;\n}";
        var (_, bag) = ParseAndAnalyze(source, new CatchlessTryAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void TableDuplicateKeyAnalyzer_ReportsEV8006_OnDuplicateIdentifierKey()
    {
        var source = "val _t = { a: 1, b: 2, a: 3 };";
        var (_, bag) = ParseAndAnalyze(source, new TableDuplicateKeyAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8006");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("'a'");
    }

    [Test]
    public void TableDuplicateKeyAnalyzer_ReportsEV8006_OnDuplicateStringKey()
    {
        var source = "val _t = { \"key\" => 1, \"key\" => 2 };";
        var (_, bag) = ParseAndAnalyze(source, new TableDuplicateKeyAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8006");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("'key'");
    }

    [Test]
    public void Analyze_WithCustomSyntaxNodeAction_ReportsRegisteredDiagnostic()
    {
        var customDescriptor = new DiagnosticDescriptor(
            "CUSTOM001",
            "Custom warning",
            "Found custom return",
            DiagnosticCategory.Inspection,
            DiagnosticSeverity.Warning
        );

        var customAnalyzer = new CustomReturnAnalyzer(customDescriptor);
        var source = "ret 42;";
        var (_, bag) = ParseAndAnalyze(source, customAnalyzer);

        bag.Count.ShouldBe(1);
        bag.Diagnostics.First().Id.ShouldBe("CUSTOM001");
    }

    private sealed class CustomReturnAnalyzer : IDiagnosticAnalyzer
    {
        private readonly DiagnosticDescriptor _descriptor;

        public CustomReturnAnalyzer(DiagnosticDescriptor descriptor)
        {
            _descriptor = descriptor;
            SupportedDiagnostics = [descriptor];
        }

        public IReadOnlyCollection<DiagnosticDescriptor> SupportedDiagnostics { get; }

        public void Initialize(AnalysisContext context)
        {
            context.RegisterSyntaxNodeAction<RetStatement>(ctx =>
            {
                ctx.ReportDiagnostic(_descriptor.Create(ctx.GetLocation()));
            });
        }
    }

    [Test]
    public void DangerousUnsafeDerefAfterElvisAnalyzer_ReportsEV8007_WhenUnsafeFollowsSafe()
    {
        var source = "val a = nil; val _x = a?.b.c;";
        var (_, bag) = ParseAndAnalyze(source, new DangerousUnsafeDerefAfterElvisAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8007");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("'c'");
        diag.Location.ShouldBe(new("test.vil", 1, 27, 1, 29, 26, 2));
    }

    [Test]
    public void DangerousUnsafeDerefAfterElvisAnalyzer_NoWarning_WhenChainIsAllSafe()
    {
        var source = "val a = nil; val _x = a?.b?.c;";
        var (_, bag) = ParseAndAnalyze(source, new DangerousUnsafeDerefAfterElvisAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void DangerousUnsafeDerefAfterElvisAnalyzer_NoWarning_WhenNoSafeNavigation()
    {
        var source = "val a = { b: { c: 1 } }; val _x = a.b.c;";
        var (_, bag) = ParseAndAnalyze(source, new DangerousUnsafeDerefAfterElvisAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void DangerousUnsafeDerefAfterElvisAnalyzer_NoWarning_WhenProtectedByNonNilAssertion()
    {
        var source = "val a = nil; val _x = a?.b!.c;";
        var (_, bag) = ParseAndAnalyze(source, new DangerousUnsafeDerefAfterElvisAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void RedundantSafeNavigationAnalyzer_ReportsEV8008_OnTableLiteral()
    {
        var source = "val _x = { prop: 1 }?.prop;";
        var (_, bag) = ParseAndAnalyze(source, new RedundantSafeNavigationAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8008");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
    }

    [Test]
    public void RedundantSafeNavigationAnalyzer_ReportsEV8008_OnArrayLiteral()
    {
        var source = "val _x = [1, 2]?[0];";
        var (_, bag) = ParseAndAnalyze(source, new RedundantSafeNavigationAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8008");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
    }

    [Test]
    public void RedundantSafeNavigationAnalyzer_ReportsEV8008_OnBuiltinSingleton()
    {
        var source = "val _x = math?.sqrt;";
        var (_, bag) = ParseAndAnalyze(source, new RedundantSafeNavigationAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8008");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("math");
    }

    [Test]
    public void RedundantSafeNavigationAnalyzer_ReportsEV8008_OnAliasedUse()
    {
        var (_, bag) = ParseAndAnalyze(
            "use \"module\" as imported; val _value = imported?.member;",
            new RedundantSafeNavigationAnalyzer()
        );

        bag.Count.ShouldBe(1);
        bag.Diagnostics.Single().Id.ShouldBe("EV8008");
        bag.Diagnostics.Single().Message.ShouldContain("imported");
    }

    [Test]
    public void RedundantSafeNavigationAnalyzer_NoWarning_OnPotentiallyNilTopLevelValue()
    {
        var (_, bag) = ParseAndAnalyze(
            "val potentiallyNil = nil; val _value = potentiallyNil?.member;",
            new RedundantSafeNavigationAnalyzer()
        );

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void RedundantSafeNavigationAnalyzer_ReportsEV8008_OnNonNilAssertion()
    {
        var source = "val user = nil; val _x = user!?.prop;";
        var (_, bag) = ParseAndAnalyze(source, new RedundantSafeNavigationAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8008");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
    }

    [Test]
    public void RedundantSafeNavigationAnalyzer_NoWarning_OnAmbientGlobal()
    {
        var source = "val _x = CONFIG?.port;";
        var (_, bag) = ParseAndAnalyze(source, new RedundantSafeNavigationAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void RedundantSafeNavigationAnalyzer_NoWarning_OnLocalVariable()
    {
        var source = "val a = nil; val _x = a?.prop;";
        var (_, bag) = ParseAndAnalyze(source, new RedundantSafeNavigationAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void InvalidConditionalAssignmentAnalyzer_ReportsEV8009_OnUnsafeChainTarget()
    {
        var source = "val a = { b: nil }; a?.b.c = 10;";
        var (_, bag) = ParseAndAnalyze(source, new InvalidConditionalAssignmentAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8009");
        diag.Severity.ShouldBe(DiagnosticSeverity.Error);
    }

    [Test]
    public void InvalidConditionalAssignmentAnalyzer_ReportsEV8009_OnImmutableLiteral()
    {
        var source = "val _x = ({ }?.prop = 10);";
        var (_, bag) = ParseAndAnalyze(source, new InvalidConditionalAssignmentAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8009");
        diag.Severity.ShouldBe(DiagnosticSeverity.Error);
    }

    [Test]
    public void InvalidConditionalAssignmentAnalyzer_NoWarning_OnValidSafeAssignment()
    {
        var source = "val a = nil; a?.prop = 10;";
        var (_, bag) = ParseAndAnalyze(source, new InvalidConditionalAssignmentAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void InvalidConditionalAssignmentAnalyzer_NoWarning_OnChainedSafeAssignment()
    {
        var source = "val a = nil; a?.b?.c = 10;";
        var (_, bag) = ParseAndAnalyze(source, new InvalidConditionalAssignmentAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void RedundantNilCoalesceAnalyzer_ReportsEV8010_OnGuaranteedNonNilLiteral()
    {
        var source = "val _x = { } ?? { default: 1 };";
        var (_, bag) = ParseAndAnalyze(source, new RedundantNilCoalesceAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8010");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
    }

    [Test]
    public void RedundantNilCoalesceAnalyzer_ReportsEV8010_OnRightHandNil()
    {
        var source = "val a = nil; val _x = a ?? nil;";
        var (_, bag) = ParseAndAnalyze(source, new RedundantNilCoalesceAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8010");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("nil");
    }

    [Test]
    public void RedundantNilCoalesceAnalyzer_ReportsEV8010_OnNonNilAssertion()
    {
        var source = "val user = nil; val _x = user! ?? \"fallback\";";
        var (_, bag) = ParseAndAnalyze(source, new RedundantNilCoalesceAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8010");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
    }

    [Test]
    public void RedundantNilCoalesceAnalyzer_NoWarning_OnAmbientGlobal()
    {
        var source = "val _x = CONFIG ?? { default: 1 };";
        var (_, bag) = ParseAndAnalyze(source, new RedundantNilCoalesceAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void RedundantNilCoalesceAnalyzer_NoWarning_OnNilableExpression()
    {
        var source = "val user = nil; val _x = user?.name ?? \"anon\";";
        var (_, bag) = ParseAndAnalyze(source, new RedundantNilCoalesceAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void UncheckedNilInvocationAnalyzer_ReportsEV8011_OnConditionalIndexInvocation()
    {
        var source = "val obj = nil; (obj?.callback)();";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedNilInvocationAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8011");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("'callback'");
    }

    [Test]
    public void UncheckedNilInvocationAnalyzer_NoWarning_OnNormalInvocation()
    {
        var source = "val obj = { callback: fn() {} }; obj.callback();";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedNilInvocationAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void UncheckedNilInvocationAnalyzer_NoWarning_OnSafeFunctionInvocation()
    {
        var source = "val obj = nil; obj?.callback?();";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedNilInvocationAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void UncheckedNilInvocationAnalyzer_ReportsEV8011_OnUncheckedSelfInvocation()
    {
        var source = "val obj = nil; obj?.child:method();";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedNilInvocationAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8011");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("'method'");
    }

    [Test]
    public void UncheckedNilInvocationAnalyzer_NoWarning_OnSafeSelfInvocation()
    {
        var source = "val obj = nil; obj?.child?:method();";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedNilInvocationAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void NilComparisonTypeMismatchAnalyzer_ReportsEV8012_OnRelationalComparison()
    {
        var source = "val score = 10; val _x = score > nil;";
        var (_, bag) = ParseAndAnalyze(source, new NilComparisonTypeMismatchAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8012");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("'>'");
    }

    [Test]
    public void NilComparisonTypeMismatchAnalyzer_ReportsEV8012_OnReversedRelationalComparison()
    {
        var source = "val count = 5; val _y = nil <= count;";
        var (_, bag) = ParseAndAnalyze(source, new NilComparisonTypeMismatchAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8012");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("'<='");
    }

    [Test]
    public void NilComparisonTypeMismatchAnalyzer_NoWarning_OnEqualityComparison()
    {
        var source = "val score = 10; val _x = score == nil; val _y = score != nil;";
        var (_, bag) = ParseAndAnalyze(source, new NilComparisonTypeMismatchAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void NilBranchExhaustivenessAnalyzer_ReportsEV8013_WhenNilAndElseMissing()
    {
        var source = "val user = nil; val _x = by (user?.status) { 1 => \"active\", 2 => \"inactive\" };";
        var (_, bag) = ParseAndAnalyze(source, new NilBranchExhaustivenessAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8013");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
    }

    [Test]
    public void NilBranchExhaustivenessAnalyzer_NoWarning_WhenElsePresent()
    {
        var source = "val user = nil; val _x = by (user?.status) { 1 => \"active\", else: \"unknown\" };";
        var (_, bag) = ParseAndAnalyze(source, new NilBranchExhaustivenessAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void NilBranchExhaustivenessAnalyzer_NoWarning_WhenNilArmPresent()
    {
        var source = "val user = nil; val _x = by (user?.status) { 1 => \"active\", nil => \"none\" };";
        var (_, bag) = ParseAndAnalyze(source, new NilBranchExhaustivenessAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void NilBranchExhaustivenessAnalyzer_NoWarning_WhenQualifierNotConditional()
    {
        var source = "val user = { status: 1 }; val _x = by (user.status) { 1 => \"active\" };";
        var (_, bag) = ParseAndAnalyze(source, new NilBranchExhaustivenessAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void UncheckedGlobalDereferenceAnalyzer_ReportsEV8014_OnAmbientGlobal()
    {
        var source = "val _port = CONFIG.port;";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedGlobalDereferenceAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8014");
        diag.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diag.Message.ShouldContain("'CONFIG'");
    }

    [Test]
    public void UncheckedGlobalDereferenceAnalyzer_NoWarning_OnSafeNavigation()
    {
        var source = "val _port = CONFIG?.port;";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedGlobalDereferenceAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void UncheckedGlobalDereferenceAnalyzer_NoWarning_OnBuiltinSingleton()
    {
        var source = "val _x = math.sqrt;";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedGlobalDereferenceAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void UncheckedGlobalDereferenceAnalyzer_NoWarning_OnAliasedUse()
    {
        var (_, bag) = ParseAndAnalyze(
            "use \"module\" as imported; val _member = imported.member;",
            new UncheckedGlobalDereferenceAnalyzer()
        );

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void UncheckedGlobalDereferenceAnalyzer_NoWarning_OnLocalVariable()
    {
        var source = "val local_cfg = { port: 8080 }; val _port = local_cfg.port;";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedGlobalDereferenceAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void UncheckedGlobalDereferenceAnalyzer_NoWarning_OnLocalVariablesInInterpolatedExpressions()
    {
        var source = "fn test() { val t = { name: \"EVIL\" }; val arr = array { 100 }; val _result = $\"${t.name} ${arr[0]}\"; }";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedGlobalDereferenceAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void Analyze_WithAmbientGlobalInInterpolatedExpression_ReportsDereference()
    {
        var source = "val _port = $\"${CONFIG.port}\";";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedGlobalDereferenceAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8014");
        diag.Message.ShouldContain("'CONFIG'");
    }

    [Test]
    public void UncheckedGlobalDereferenceAnalyzer_NoWarning_OnParameter()
    {
        var source = "fn test(param_cfg) { val _port = param_cfg.port; }";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedGlobalDereferenceAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void UncheckedGlobalDereferenceAnalyzer_NoWarning_OnLoopVariable()
    {
        var source = "val items = [{ a: 1 }]; each (rw val item : items) { val _x = item.a; }";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedGlobalDereferenceAnalyzer());

        bag.Count.ShouldBe(0);
    }

    [Test]
    public void Analyze_OutsideNestedBlockScope_ReportsOutOfScopeGlobalDereference()
    {
        var source = "if (true) { val local_cfg = { port: 8080 }; val _inside = local_cfg.port; } val _outside = local_cfg.port;";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedGlobalDereferenceAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8014");
        diag.Message.ShouldContain("'local_cfg'");
    }

    [Test]
    public void Analyze_OutsideForScope_ReportsOutOfScopeLoopVariableDereference()
    {
        var source = "for (rw val loop_cfg = {}; true; loop_cfg = {}) { val _inside = loop_cfg.port; } val _outside = loop_cfg.port;";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedGlobalDereferenceAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8014");
        diag.Message.ShouldContain("'loop_cfg'");
    }

    [Test]
    public void Analyze_OutsideCatchScope_ReportsOutOfScopeCaughtVariableDereference()
    {
        var source = "try { throw 1; } catch (caught) { val _inside = caught.port; } val _outside = caught.port;";
        var (_, bag) = ParseAndAnalyze(source, new UncheckedGlobalDereferenceAnalyzer());

        bag.Count.ShouldBe(1);
        var diag = bag.Diagnostics.First();
        diag.Id.ShouldBe("EV8014");
        diag.Message.ShouldContain("'caught'");
    }

    [Test]
    public void Analyze_IdiomaticScript_ReportsNoDiagnostics()
    {
        var source = @"
            fn process_user(user) {
                val name = user?.name ?? ""anonymous"";
                val age = user?.profile?.age;
                val active = by (user?.status) {
                    1 -> true,
                    nil -> false,
                    else: false
                };
                ret { name: name, age: age, active: active };
            }

            val u = { name: ""Alice"", profile: { age: 30 }, status: 1 };
            val _res = process_user(u);
        ";

        var driver = AnalyzerDriver.CreateDefault();
        var parserBag = new DiagnosticBag();
        var parser = new Parser(parserBag, "test.vil");
        var program = parser.Parse(source);

        var analysisBag = new DiagnosticBag();
        driver.Analyze(program, "test.vil", analysisBag);

        analysisBag.Count.ShouldBe(0);
    }

    private sealed class ScopedSymbolAnalysisCaptureAnalyzer : IDiagnosticAnalyzer
    {
        public IReadOnlyCollection<DiagnosticDescriptor> SupportedDiagnostics { get; } = [];
        public ScopedSymbolAnalysis? Analysis { get; private set; }

        public void Initialize(AnalysisContext context)
        {
            context.RegisterProgramAction(programContext => Analysis = programContext.ScopedSymbols);
        }
    }
}
