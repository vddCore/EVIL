namespace EVIL.Assessment.Tests.Core.Analysis;

using System.Collections.Generic;
using EVIL.Core.Analysis;
using EVIL.Core.Diagnostics;

internal sealed class ConfiguredAmbientGlobalAnalyzer : IDiagnosticAnalyzer
{
    private readonly string[] _symbols;

    public IReadOnlyCollection<DiagnosticDescriptor> SupportedDiagnostics { get; } = [];

    public ConfiguredAmbientGlobalAnalyzer(IEnumerable<string> symbols)
    {
        _symbols = [..symbols];
    }

    public void Initialize(AnalysisContext context)
    {
        foreach (var symbol in _symbols)
        {
            context.SymbolResolver.AddAmbientConfigured(symbol);
        }
    }
}