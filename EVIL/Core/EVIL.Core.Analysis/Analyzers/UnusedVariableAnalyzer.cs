namespace EVIL.Core.Analysis.Analyzers;

using System.Collections.Generic;
using EVIL.Core.Diagnostics;

public sealed class UnusedVariableAnalyzer : IDiagnosticAnalyzer
{
    public IReadOnlyCollection<DiagnosticDescriptor> SupportedDiagnostics { get; } = [
        CompilerDiagnostics.UnusedVariable
    ];

    public void Initialize(AnalysisContext context)
    {
        context.RegisterProgramAction(AnalyzeProgram);
    }

    private static void AnalyzeProgram(ProgramAnalysisContext context)
    {
        foreach (var symbol in context.ScopedSymbols.Symbols)
        {
            if (symbol is { Kind: ScopedSymbolKind.Local, IsReferenced: false } 
                && !symbol.Name.StartsWith('_'))
            {
                context.DiagnosticSink.Report(
                    CompilerDiagnostics.UnusedVariable.Create(
                        symbol.Location,
                        symbol.Name
                    )
                );
            }
        }
    }
}
