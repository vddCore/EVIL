# Adding Analyzers

This guide describes how to add a diagnostic analyzer to EVIL. Built-in analyzers are implemented in `EVIL/Core/EVIL.Core.Analysis/Analyzers/`; diagnostic descriptors are defined in `EVIL/Core/EVIL.Core.Diagnostics/`.

For a step-by-step worked example, see the [Redundant Empty Blocks tutorial](TUTORIAL.md).

## Choose an analysis scope

Use a syntax-node action when a rule can be decided from one AST node and its existing context. Use a program action for checks that need to inspect multiple nodes or declarations across the program. Syntax-node analyzers should generally stay focused on their rule rather than introducing a whole-program traversal.

Analyzers implement `IDiagnosticAnalyzer` and register their work in `Initialize` through `AnalysisContext.RegisterSyntaxNodeAction<TNode>` or `RegisterProgramAction`. The driver invokes registered actions in `AnalyzerDriver.Analyze`; built-in analyzers must also be added to `AnalyzerDriver.CreateDefault()`.

## Define a diagnostic

Add a `DiagnosticDescriptor` in the appropriate `CompilerDiagnostics` partial class. Give it a unique diagnostic ID, a concise title, a message format with placeholders for rule-specific details, the right category and severity, and a description or help link where appropriate. Expose the descriptor through the analyzer's `SupportedDiagnostics` collection and report diagnostics with the location of the relevant syntax.

For syntax-node actions, `SyntaxNodeAnalysisContext` provides the node, file path, symbol resolver, diagnostic sink, and `GetLocation()` helpers. For program actions, use `ProgramAnalysisContext`; it exposes the program, resolver, and equivalent diagnostic-reporting facilities.

## Reuse scoped-symbol facts

For rules involving local variables or function parameters, access `ProgramAnalysisContext.ScopedSymbols` instead of adding another scope-aware AST walker. The result is computed lazily and cached for the current `AnalyzerDriver.Analyze` call, so multiple program analyzers share one traversal. Programs whose analyzers never request these facts do not run that traversal.

`ScopedSymbolAnalysis.Symbols` contains one `ScopedSymbolFact` per local declaration or parameter. Each fact has its name, declaration location and kind, parameter optionality and `rw` status, plus these usage facts:

- `IsReferenced`, `ReferenceCount`, and `Uses` describe resolved symbol-use occurrences, including writes; `Uses` is read-only and each `ScopedSymbolUseFact` has a source `Location` and a `ScopedSymbolUseKind` (`Read`, `Write`, or `ReadWrite`).
- `ReadCount` counts reads, including the read side of read/write operations. `DirectWriteCount` counts direct writes, including read/write operations; `IsDirectlyWritten` is its boolean summary.
- `IsCaptured` is true when a use resolves to the declaration from a nested function scope.

The walker resolves each use to the nearest lexical declaration, preserving shadowing and closure captures. A simple assignment to a symbol is a `Write`; a compound assignment, increment, or decrement is a `ReadWrite`. Using a symbol as the base of a member or index mutation is a read of that symbol, not a direct write to its binding. These are syntax-level facts, not control-flow or reachability guarantees.

Keep analyzer policy in the analyzer. For example, the shared facts do not decide whether a name should be ignored or whether an unused declaration should be reported. If a scope-based rule needs another broadly reusable fact, extend the rule-neutral fact model and walker with regression tests. Keep analyses that need different kinds of information, such as control-flow or type facts, in a suitable separate pass rather than making scoped-symbol analysis a universal framework.

## Implement and register the analyzer

1. Add an analyzer class under `EVIL/Core/EVIL.Core.Analysis/Analyzers/` that implements `IDiagnosticAnalyzer`.
2. Add and expose its diagnostic descriptor, then implement the rule and report at the most useful source location.
3. Use a syntax-node action for node-local checks; use a program action and shared `ScopedSymbols` for rules that need resolved local/parameter usage.
4. Add the analyzer to `AnalyzerDriver.CreateDefault()` when it should run by default. Tests can also instantiate an `AnalyzerDriver` with only the analyzer under test.
5. Add focused regression tests in `Assessment/Tests/Core/EVIL.Assessment.Tests.Core.Grammar/AnalysisTests.cs`. Cover both positive and negative cases, diagnostic ID/message/location, and scope boundaries when applicable.

Run the focused tests and then the grammar test project:

```bash
dotnet test Assessment/Tests/Core/EVIL.Assessment.Tests.Core.Grammar/EVIL.Assessment.Tests.Core.Grammar.csproj --filter FullyQualifiedName~AnalysisTests --no-restore
dotnet test Assessment/Tests/Core/EVIL.Assessment.Tests.Core.Grammar/EVIL.Assessment.Tests.Core.Grammar.csproj --no-restore
```