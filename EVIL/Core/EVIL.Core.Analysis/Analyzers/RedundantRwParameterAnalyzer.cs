namespace EVIL.Core.Analysis.Analyzers;

using System.Collections.Generic;
using EVIL.Core.Diagnostics;

public sealed class RedundantRwParameterAnalyzer : IDiagnosticAnalyzer
{
    public IReadOnlyCollection<DiagnosticDescriptor> SupportedDiagnostics { get; } = [
        CompilerDiagnostics.RedundantRwParameter
    ];

    public void Initialize(AnalysisContext context)
    {
        context.RegisterProgramAction(AnalyzeProgram);
    }

    private static void AnalyzeProgram(ProgramAnalysisContext context)
    {
        foreach (var symbol in context.ScopedSymbols.Symbols)
        {
            if (symbol.IsParameter && symbol.IsReadWrite && !symbol.IsDirectlyWritten)
            {
                context.DiagnosticSink.Report(
                    CompilerDiagnostics.RedundantRwParameter.Create(
                        symbol.Location,
                        symbol.Name
                    )
                );
            }
        }
    }
}