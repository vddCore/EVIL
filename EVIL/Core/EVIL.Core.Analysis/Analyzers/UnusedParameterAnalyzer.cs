namespace EVIL.Core.Analysis.Analyzers;

using System.Collections.Generic;
using EVIL.Core.Diagnostics;

public sealed class UnusedParameterAnalyzer : IDiagnosticAnalyzer
{
    public IReadOnlyCollection<DiagnosticDescriptor> SupportedDiagnostics { get; } = [
        CompilerDiagnostics.UnusedParameter
    ];

    public void Initialize(AnalysisContext context)
    {
        context.RegisterProgramAction(AnalyzeProgram);
    }

    private static void AnalyzeProgram(ProgramAnalysisContext context)
    {
        foreach (var symbol in context.ScopedSymbols.Symbols)
        {
            if (symbol.IsParameter &&
                !symbol.IsReferenced &&
                !symbol.Name.StartsWith('_'))
            {
                context.DiagnosticSink.Report(
                    CompilerDiagnostics.UnusedParameter.Create(
                        symbol.Location,
                        symbol.IsOptional ? "optional" : "required",
                        symbol.Name
                    )
                );
            }
        }
    }
}