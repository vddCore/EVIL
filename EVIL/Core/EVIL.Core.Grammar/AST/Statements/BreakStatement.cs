namespace EVIL.Core.Grammar.AST.Statements;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;

public sealed class BreakStatement : Statement
{
    public IdentifierNode? Label { get; }

    public BreakStatement(IdentifierNode? label = null)
    {
        Label = label;
        Reparent(Label);
    }
}