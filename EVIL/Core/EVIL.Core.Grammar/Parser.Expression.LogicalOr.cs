namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private Expression LogicalOrExpression()
    {
        var node = LogicalAndExpression();
        var token = CurrentToken;

        while (token.Type == TokenType.LogicalOr)
        {
            var location = Match(Token.LogicalOr);
            
            node = new BinaryExpression(
                node,
                LogicalAndExpression(),
                BinaryOperationType.LogicalOr
            ) { Location = location };

            token = CurrentToken;
        }

        return node;
    }
}