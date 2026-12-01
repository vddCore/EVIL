namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private Expression LogicalAndExpression()
    {
        var node = InclusiveOrExpression();
        var token = CurrentToken;

        while (token.Type == TokenType.LogicalAnd)
        {
            var location = Match(Token.LogicalAnd);
            
            node = new BinaryExpression(
                node,
                InclusiveOrExpression(),
                BinaryOperationType.LogicalAnd
            ) { Location = location };

            token = CurrentToken;
        }

        return node;
    }
}