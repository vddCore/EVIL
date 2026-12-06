namespace EVIL.Core.Analysis.Analyzers;

using System.Collections.Generic;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Expressions;

public sealed class NameOfUndefinedSymbolAnalyzer : IDiagnosticAnalyzer
{
    public IReadOnlyCollection<DiagnosticDescriptor> SupportedDiagnostics { get; } = [
        CompilerDiagnostics.NameOfUndefinedSymbol
    ];

    public void Initialize(AnalysisContext context)
    {
        context.RegisterSyntaxNodeAction<NameOfExpression>(AnalyzeNameOfExpression);
    }

    private static void AnalyzeNameOfExpression(SyntaxNodeAnalysisContext<NameOfExpression> context)
    {
        var node = context.Node;

        if (node.SuppressWarning
            || !context.SymbolResolver.IsDynamicAmbientGlobal(node.RootName, node))
        {
            return;
        }

        context.ReportDiagnostic(
            CompilerDiagnostics.NameOfUndefinedSymbol.Create(
                node.RootLocation with { FilePath = context.FilePath },
                node.RootName
            )
        );
    }
}