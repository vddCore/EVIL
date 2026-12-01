namespace EVIL.Core.Analysis;

using System;
using System.Collections.Generic;
using System.Linq;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Miscellaneous;

public enum ScopedSymbolKind
{
    Local,
    Parameter
}

public enum ScopedSymbolUseKind
{
    Read,
    Write,
    ReadWrite
}

public sealed record ScopedSymbolUseFact(
    SourceLocation Location,
    ScopedSymbolUseKind Kind
);

public sealed class ScopedSymbolFact
{
    private readonly List<ScopedSymbolUseFact> _uses = [];

    public string Name { get; }
    public SourceLocation Location { get; }
    public ScopedSymbolKind Kind { get; }
    public bool IsParameter => Kind == ScopedSymbolKind.Parameter;
    public bool IsOptional { get; }
    public bool IsReadWrite { get; }
    public bool IsReferenced => ReferenceCount > 0;
    public bool IsDirectlyWritten => DirectWriteCount > 0;
    public bool IsCaptured { get; private set; }
    public int ReferenceCount => _uses.Count;
    public int ReadCount => _uses.Count(use => use.Kind is ScopedSymbolUseKind.Read or ScopedSymbolUseKind.ReadWrite);
    public int DirectWriteCount => _uses.Count(use => use.Kind is ScopedSymbolUseKind.Write or ScopedSymbolUseKind.ReadWrite);
    public IReadOnlyList<ScopedSymbolUseFact> Uses { get; }

    internal ScopedSymbolFact(
        string name,
        SourceLocation location,
        ScopedSymbolKind kind,
        bool isOptional,
        bool isReadWrite,
        int functionDepth)
    {
        Name = name;
        Location = location;
        Kind = kind;
        IsOptional = isOptional;
        IsReadWrite = isReadWrite;
        FunctionDepth = functionDepth;
        Uses = _uses.AsReadOnly();
    }

    internal int FunctionDepth { get; }

    internal void AddUse(SourceLocation location, ScopedSymbolUseKind kind, int functionDepth)
    {
        _uses.Add(new ScopedSymbolUseFact(location, kind));
        if (functionDepth > FunctionDepth)
        {
            IsCaptured = true;
        }
    }
}

public sealed class ScopedSymbolAnalysis
{
    public IReadOnlyList<ScopedSymbolFact> Symbols { get; }

    private ScopedSymbolAnalysis(IReadOnlyList<ScopedSymbolFact> symbols)
    {
        Symbols = symbols;
    }

    internal static ScopedSymbolAnalysis Create(string filePath, ProgramNode program)
    {
        var walker = new ScopedSymbolAnalysisWalker(filePath);
        walker.Walk(program);
        return new ScopedSymbolAnalysis(Array.AsReadOnly(walker.Symbols.ToArray()));
    }
}

internal sealed class ScopedSymbolAnalysisProvider
{
    private readonly Lazy<ScopedSymbolAnalysis> _analysis;

    public ScopedSymbolAnalysisProvider(string filePath, ProgramNode program)
    {
        _analysis = new Lazy<ScopedSymbolAnalysis>(
            () => ScopedSymbolAnalysis.Create(filePath, program)
        );
    }

    public ScopedSymbolAnalysis GetAnalysis()
        => _analysis.Value;
}