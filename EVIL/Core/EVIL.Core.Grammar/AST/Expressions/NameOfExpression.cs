namespace EVIL.Core.Grammar.AST.Expressions;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Base;

public sealed class NameOfExpression : Expression
{
    public string RootName { get; }
    public string Name { get; }
    public bool SuppressWarning { get; }
    public SourceLocation RootLocation { get; }

    public NameOfExpression(
        string rootName,
        string name,
        bool suppressWarning,
        SourceLocation rootLocation)
    {
        RootName = rootName;
        Name = name;
        SuppressWarning = suppressWarning;
        RootLocation = rootLocation;
    }
}