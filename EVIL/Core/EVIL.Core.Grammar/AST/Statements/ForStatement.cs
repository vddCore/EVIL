namespace EVIL.Core.Grammar.AST.Statements;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;

public sealed class ForStatement : Statement
{
    public IdentifierNode? Label { get; }
    public List<Statement> Assignments { get; }
    public Expression Condition { get; }
    public List<Statement> IterationStatements { get; }
    public Statement Statement { get; }

    public ForStatement(
        List<Statement> assignments, 
        Expression condition, 
        List<Statement> iterationStatements,
        Statement statement,
        IdentifierNode? label = null)
    {
        Label = label;
        Assignments = assignments;
        Condition = condition;
        IterationStatements = iterationStatements;
        Statement = statement;

        Reparent(Label);
        Reparent(Assignments);
        Reparent(IterationStatements);
        Reparent(Condition);
        Reparent(Statement);
    }
}