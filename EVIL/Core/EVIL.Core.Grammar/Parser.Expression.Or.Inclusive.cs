namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private Expression InclusiveOrExpression()
    {
        var node = ExclusiveOrExpression();
        var token = CurrentToken;

        while (token.Type == TokenType.BitwiseOr)
        {
            var location = Match(Token.BitwiseOr);
            
            node = new BinaryExpression(
                node,
                ExclusiveOrExpression(),
                BinaryOperationType.BitwiseOr
            ) { Location = location };

            token = CurrentToken;
        }

        return node;
    }
}