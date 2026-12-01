namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private Expression UnaryExpression()
    {
        var token = CurrentToken;

        switch (token.Type)
        {
            case TokenType.AsString:
            {
                var location = Match(Token.AsString);
                
                return new UnaryExpression(
                    UnaryExpression(),
                    UnaryOperationType.ToString
                ) { Location = location };
            }
            
            case TokenType.Plus:
            {
                var location = Match(Token.Plus);
                
                return new UnaryExpression(
                    UnaryExpression(),
                    UnaryOperationType.Plus
                ) { Location = location };
            }
            
            case TokenType.Minus:
            {
                var location = Match(Token.Minus);
                
                return new UnaryExpression(
                    UnaryExpression(),
                    UnaryOperationType.Minus
                ) { Location = location };
            }
            
            case TokenType.LogicalNot:
            {
                var location = Match(Token.LogicalNot);
                
                return new UnaryExpression(
                    UnaryExpression(),
                    UnaryOperationType.LogicalNot
                ) { Location = location };
            }
            
            case TokenType.BitwiseNot:
            {
                var location = Match(Token.BitwiseNot);
                
                return new UnaryExpression(
                    UnaryExpression(),
                    UnaryOperationType.BitwiseNot
                ) { Location = location };
            }
            
            case TokenType.AsNumber:
            {
                var location = Match(Token.AsNumber);
                
                return new UnaryExpression(
                    UnaryExpression(),
                    UnaryOperationType.ToNumber
                ) { Location = location };
            }
            
            case TokenType.Length:
            {
                var location = Match(Token.Length);
                
                return new UnaryExpression(
                    UnaryExpression(),
                    UnaryOperationType.Length
                ) { Location = location };
            }
            
            default: return PostfixExpression();
        }
    }
}