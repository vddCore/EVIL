namespace EVIL.Core.Grammar.AST.Statements;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;

public sealed class DoWhileStatement : Statement
{
    public IdentifierNode? Label { get; }
    public Expression Condition { get; }
    public Statement Statement { get; }

    public DoWhileStatement(
        Expression condition,
        Statement statement,
        IdentifierNode? label = null)
    {
        Label = label;
        Condition = condition;
        Statement = statement;

        Reparent(Label, Condition, Statement);
    }
}