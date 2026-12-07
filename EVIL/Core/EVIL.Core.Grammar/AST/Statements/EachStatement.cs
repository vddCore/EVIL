namespace EVIL.Core.Grammar.AST.Statements;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;

public sealed class EachStatement : Statement
{
    public IdentifierNode? Label { get; }
    public IdentifierNode KeyIdentifier { get; }
    public IdentifierNode? ValueIdentifier { get; }
        
    public Expression Iterable { get; }
    public Statement Statement { get; }

    public EachStatement(
        IdentifierNode keyIdentifier,
        IdentifierNode? valueIdentifier,
        Expression iterable,
        Statement statement,
        IdentifierNode? label = null)
    {
        Label = label;
        KeyIdentifier = keyIdentifier;
        ValueIdentifier = valueIdentifier;
        Iterable = iterable;
        Statement = statement;

        Reparent(Label, KeyIdentifier);
        Reparent(ValueIdentifier);
        Reparent(Iterable, Statement);
    }
}