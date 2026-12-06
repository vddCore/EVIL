namespace EVIL.Core.Analysis;

using System.Collections.Generic;
using System.Linq;
using EVIL.Core.Diagnostics;
using EVIL.Core.Analysis.Analyzers;
using EVIL.Core.Grammar.AST.Miscellaneous;

public sealed class AnalyzerDriver
{
    private readonly List<IDiagnosticAnalyzer> _analyzers = [];
    private readonly string[]? _builtInSymbols;

    public IReadOnlyList<IDiagnosticAnalyzer> Analyzers => _analyzers;

    public AnalyzerDriver(
        IEnumerable<IDiagnosticAnalyzer>? analyzers = null,
        IEnumerable<string>? builtInSymbols = null)
    {
        if (analyzers is not null)
        {
            _analyzers.AddRange(analyzers);
        }

        _builtInSymbols = builtInSymbols?.ToArray();
    }

    public AnalyzerDriver AddAnalyzer(IDiagnosticAnalyzer analyzer)
    {
        _analyzers.Add(analyzer);
        return this;
    }

    public AnalyzerDriver AddAnalyzers(IEnumerable<IDiagnosticAnalyzer> analyzers)
    {
        _analyzers.AddRange(analyzers);
        return this;
    }

    public static AnalyzerDriver CreateDefault(IEnumerable<string>? builtInSymbols = null)
    {
        return new AnalyzerDriver(builtInSymbols: builtInSymbols)
            .AddAnalyzer(new MissingByElseArmAnalyzer())
            .AddAnalyzer(new RedundantSelfParameterAnalyzer())
            .AddAnalyzer(new UnusedVariableAnalyzer())
            .AddAnalyzer(new UnusedParameterAnalyzer())
            .AddAnalyzer(new RedundantRwParameterAnalyzer())
            .AddAnalyzer(new UnreachableCodeAnalyzer())
            .AddAnalyzer(new CatchlessTryAnalyzer())
            .AddAnalyzer(new TableDuplicateKeyAnalyzer())
            .AddAnalyzer(new DangerousUnsafeDerefAfterElvisAnalyzer())
            .AddAnalyzer(new RedundantSafeNavigationAnalyzer())
            .AddAnalyzer(new InvalidConditionalAssignmentAnalyzer())
            .AddAnalyzer(new RedundantNilCoalesceAnalyzer())
            .AddAnalyzer(new UncheckedNilInvocationAnalyzer())
            .AddAnalyzer(new NilComparisonTypeMismatchAnalyzer())
            .AddAnalyzer(new NilBranchExhaustivenessAnalyzer())
            .AddAnalyzer(new UncheckedGlobalDereferenceAnalyzer())
            .AddAnalyzer(new NameOfUndefinedSymbolAnalyzer());
    }

    public void Analyze(ProgramNode program, string filePath, IDiagnosticSink sink)
    {
        if (_analyzers.Count == 0) return;

        var context = new AnalysisContext(_builtInSymbols);
        foreach (var analyzer in _analyzers)
        {
            analyzer.Initialize(context);
        }

        context.SymbolResolver.IndexProgram(program);

        var programContext = new ProgramAnalysisContext(
            filePath,
            program,
            sink,
            context.SymbolResolver
        );
        
        foreach (var action in context.ProgramActions)
        {
            action(programContext);
        }

        if (context.SyntaxNodeActions.Count > 0)
        {
            var walker = new AstWalker
            {
                NodeVisiting = node =>
                {
                    var nodeType = node.GetType();
                    
                    foreach (var (registeredType, actionList) in context.SyntaxNodeActions)
                    {
                        if (registeredType.IsAssignableFrom(nodeType))
                        {
                            var syntaxCtx = new SyntaxNodeAnalysisContext(
                                filePath,
                                node,
                                sink,
                                context.SymbolResolver
                            );
                            
                            foreach (var action in actionList)
                            {
                                action(syntaxCtx);
                            }
                        }
                    }
                }
            };

            walker.Walk(program);
        }
    }
}
