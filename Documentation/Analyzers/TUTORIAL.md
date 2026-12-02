# Analyzer Tutorial: Redundant Empty Blocks

This tutorial walks through a small inspection that reports an empty code block. It follows EVIL's existing analyzer APIs and test conventions. For the broader analyzer design and the shared scoped-symbol facts, see [Adding Analyzers](README.md).

The example treats every `BlockStatement` with no statements as suspicious and reports a warning at its opening brace. Real projects may have constructs where an empty block is intentional; define that policy before implementing a rule, and add exclusions or choose different wording if needed.

## 1. Define the rule and its boundaries

The AST represents a block as `EVIL.Core.Grammar.AST.Statements.BlockStatement`. Its `Statements` collection contains the statements inside the braces, so this rule's core check is `block.Statements.Count == 0`.

Use a syntax-node action because the decision depends on one block node. There is no need to traverse the whole program manually, resolve symbols, or request `ProgramAnalysisContext.ScopedSymbols`. Keep the rule's policy in the analyzer; the shared symbol analysis is intended for rules that need lexical declaration and use facts.

For example, `loc fn noOp() {}` contains an empty function-body block and should report. `loc fn work() { ret 1; }` contains a statement and should not report.

## 2. Add a diagnostic descriptor

Add a descriptor to `EVIL/Core/EVIL.Core.Diagnostics/CompilerDiagnostics.Style.cs`, inside the `CompilerDiagnostics` partial class. Check the repository for an unused diagnostic ID before choosing one; `EV8009` is used here as the next example ID after the current style diagnostics.

```csharp
public static readonly DiagnosticDescriptor RedundantEmptyBlock = new(
    "EV8009", "Redundant Empty Block",
    "Empty block has no effect; remove it or add statements.",
    DiagnosticCategory.Inspection, DiagnosticSeverity.Warning
);
```

The message is a plain format string because this rule has no per-diagnostic arguments. If the rule needs details such as a name or kind, use placeholders and pass matching arguments to `Create` when reporting.

## 3. Implement the analyzer

Create `EVIL/Core/EVIL.Core.Analysis/Analyzers/RedundantEmptyBlockAnalyzer.cs`. `IDiagnosticAnalyzer` requires the supported descriptors and an `Initialize` method. Register a callback for `BlockStatement`, then report only when its statement list is empty:

```csharp
namespace EVIL.Core.Analysis.Analyzers;

using System.Collections.Generic;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Statements;

public sealed class RedundantEmptyBlockAnalyzer : IDiagnosticAnalyzer
{
    public IReadOnlyCollection<DiagnosticDescriptor> SupportedDiagnostics { get; } = [
        CompilerDiagnostics.RedundantEmptyBlock
    ];

    public void Initialize(AnalysisContext context)
    {
        context.RegisterSyntaxNodeAction<BlockStatement>(AnalyzeBlockStatement);
    }

    private static void AnalyzeBlockStatement(SyntaxNodeAnalysisContext<BlockStatement> context)
    {
        if (context.Node.Statements.Count != 0)
        {
            return;
        }

        context.ReportDiagnostic(
            CompilerDiagnostics.RedundantEmptyBlock.Create(context.GetLocation())
        );
    }
}
```

The driver walks the AST and invokes this callback for each matching node. `GetLocation()` uses the block node's source location, which the parser sets to the opening brace. For a rule that needs a different range or node, use `context.GetLocation(node)` or construct the appropriate `SourceLocation` explicitly.

## 4. Register it with the default driver

To make the analyzer run in the built-in analyzer set, add it to `AnalyzerDriver.CreateDefault()` in `EVIL/Core/EVIL.Core.Analysis/AnalyzerDriver.cs`:

```csharp
driver.AddAnalyzer(new RedundantEmptyBlockAnalyzer());
```

Place it with the other inspection analyzers. Update the expected default analyzer count and assert that the driver contains `RedundantEmptyBlockAnalyzer` in `AnalysisTests.cs`. An analyzer does not have to be in the default driver to be tested directly; tests can pass just the analyzer under test to the existing `ParseAndAnalyze` helper.

## 5. Add positive and negative regression tests

Add tests to `Assessment/Tests/Core/EVIL.Assessment.Tests.Core.Grammar/AnalysisTests.cs`. The file already has a `ParseAndAnalyze` helper that parses source and runs the analyzers passed to it. Keep the tests focused: verify the diagnostic identity, severity, message, and location for the positive case, and verify no report when the block has content.

```csharp
[Test]
public void RedundantEmptyBlockAnalyzer_ReportsEmptyBlock()
{
    var (_, bag) = ParseAndAnalyze("loc fn noOp() {}", new RedundantEmptyBlockAnalyzer());

    bag.Count.ShouldBe(1);
    var diagnostic = bag.Diagnostics.Single();
    diagnostic.Id.ShouldBe("EV8009");
    diagnostic.Severity.ShouldBe(DiagnosticSeverity.Warning);
    diagnostic.Message.ShouldContain("Empty block");
    diagnostic.Location.FilePath.ShouldBe("test.vil");
    diagnostic.Location.Line.ShouldBe(1);
    diagnostic.Location.Column.ShouldBeGreaterThan(0);
}

[Test]
public void RedundantEmptyBlockAnalyzer_DoesNotReportNonEmptyBlock()
{
    var (_, bag) = ParseAndAnalyze("loc fn work() { ret 1; }", new RedundantEmptyBlockAnalyzer());

    bag.Count.ShouldBe(0);
}
```

`AnalysisTests.cs` already imports the test framework, assertions, diagnostics, and analyzer namespaces used above. Add any missing `using` directives if applying the example in a different test file. If you add the analyzer to the default driver, also update the existing registration test so its count and membership assertions remain accurate.

Consider additional cases based on the rule's intended scope: an empty block nested inside another statement, multiple empty blocks, or a construct where an empty body is intentional. Tests should make the diagnostic's boundaries explicit and prevent accidental reports on non-empty blocks.

## 6. Run the tests

Run the focused analyzer tests first, then the grammar test project if the change affects the built-in driver or shared parser/analyzer behavior:

```bash
dotnet test Assessment/Tests/Core/EVIL.Assessment.Tests.Core.Grammar/EVIL.Assessment.Tests.Core.Grammar.csproj --filter FullyQualifiedName~AnalysisTests --no-restore
dotnet test Assessment/Tests/Core/EVIL.Assessment.Tests.Core.Grammar/EVIL.Assessment.Tests.Core.Grammar.csproj --no-restore
```

Before submitting, check that the new ID is unique, the analyzer is registered if it should run by default, both positive and negative tests pass, and the diff has no whitespace errors.