namespace EVIL.Core.Grammar.AST.Expressions;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;

public sealed class TableExpression : Expression
{
    public List<AstNode> Initializers { get; }
    public bool Keyed { get; }

    public TableExpression(List<AstNode> initializers, bool keyed)
    {
        Initializers = initializers;
        Keyed = keyed;

        Reparent(Initializers);
    }
}