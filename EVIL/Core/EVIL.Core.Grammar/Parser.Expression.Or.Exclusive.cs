namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private Expression ExclusiveOrExpression()
    {
        var node = AndExpression();
        var token = CurrentToken;

        while (token.Type == TokenType.BitwiseXor)
        {
            var location = Match(Token.BitwiseXor);
            
            node = new BinaryExpression(
                node,
                AndExpression(),
                BinaryOperationType.BitwiseXor
            ) { Location = location };

            token = CurrentToken;
        }

        return node;
    }
}