namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Statements;

public partial class Parser
{
    private static ExpressionStatement ExpressionStatement(Expression expression)
    {
        if (!expression.IsValidExpressionStatement)
        {
            throw new ParserException(
                "Only assignment, invocation, increment, decrement and yield expressions can be used as statements.",
                expression.Location
            );
        }
            
        return new ExpressionStatement(
            expression
        ) { Location = expression.Location };
    }
}