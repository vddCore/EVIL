namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private Expression PrimaryExpression()
    {
        var token = CurrentToken;

        switch (token.Type)
        {
            case TokenType.LParenthesis:
            {
                var openingToken = CurrentToken;
                var location = Match(Token.LParenthesis);
                var node = AssignmentExpression();

                var closingToken = CurrentToken;
                Match(Token.RParenthesis);

                node.Location = location;
                
                return WithSourceRange(
                    node,
                    openingToken, 
                    closingToken
                );
            }

            case TokenType.LBrace:
            {
                return TableExpression();
            }

            case TokenType.LBracket:
            case TokenType.Array:
            {
                return ArrayExpression();
            }

            case TokenType.Error:
            {
                return ErrorExpression();
            }

            case TokenType.Ellipsis:
            {
                var location = Match(Token.Ellipsis);
                
                return new ExtraArgumentsExpression(
                    false
                ) { Location = location };
            }

            case TokenType.Fn:
            {
                return FnExpression();
            }

            case TokenType.Identifier:
            {
                return SymbolReferenceExpression();
            }

            case TokenType.Self:
            {
                return SelfExpression();
            }

            case TokenType.TypeOf:
            {
                return TypeOfExpression();
            }

            case TokenType.NameOf:
            {
                return NameOfExpression();
            }

            case TokenType.Yield:
            {
                return YieldExpression();
            }

            default:
            {
                return ConstantExpression();
            }
        }
    }
}