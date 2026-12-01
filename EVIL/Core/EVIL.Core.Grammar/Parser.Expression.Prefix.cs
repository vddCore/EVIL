namespace EVIL.Core.Grammar;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private Expression PrefixExpression()
    {
        var token = CurrentToken;

        switch (token.Type)
        {
            case TokenType.Increment:
            {
                var location = Match(Token.Increment);
                var target = UnaryExpression();
                
                if (target is IndexerExpression { IsRange: true }
                           or IndexerExpression { IsFromEndIndex: true })
                {
                    throw new ParserException(
                        "Range and from-end indexers are not assignable.",
                        location
                    );
                }

                return new IncrementationExpression(
                    target, 
                    true
                ) { Location = location };
            }
            
            case TokenType.Decrement:
            {
                var location = Match(Token.Decrement);
                return DecrementExpression(location);
            }

            default:
            {
                return UnaryExpression();
            }
        }
    }

    private Expression DecrementExpression(SourceLocation location)
    {
        var target = UnaryExpression();

        if (target is IndexerExpression { IsRange: true }
                   or IndexerExpression { IsFromEndIndex: true })
        {
            throw new ParserException(
                "Range and from-end indexers are not assignable.",
                location
            );
        }

        return new DecrementationExpression(
            target,
            true
        ) { Location = location };
    }
}