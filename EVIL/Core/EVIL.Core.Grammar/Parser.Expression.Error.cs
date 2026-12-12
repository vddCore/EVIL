namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Lexical;

public partial class Parser
{
    private ErrorExpression ErrorExpression()
    {
        var location = Match(Token.Error);
        IdentifierNode? typeIdentifier = null;

        if (CurrentToken.Type == TokenType.LessThan)
        {
            Match(Token.LessThan);
            ValidateTypeIdentifier("Invalid error type identifier.");
            typeIdentifier = Identifier();
            Match(Token.GreaterThan);
        }

        StringConstant? implicitMessage = null;

        if (CurrentToken.Type == TokenType.LParenthesis)
        {
            Match(Token.LParenthesis);
            var constant = ConstantExpression();

            if (constant is not StringConstant stringConstant)
            {
                throw new ParserException(
                    "Expected a string for the implicit error message.",
                    constant.Location
                );
            }

            implicitMessage = stringConstant;
            Match(Token.RParenthesis);
        }

        TableExpression? userData = null;

        if (implicitMessage != null)
        {
            if (CurrentToken.Type == TokenType.LBrace)
            {
                userData = TableExpression();
            }
        }
        else if (typeIdentifier == null || CurrentToken.Type == TokenType.LBrace)
        {
            userData = TableExpression();
        }
            
        return new ErrorExpression(
            implicitMessage,
            userData,
            typeIdentifier
        ) { Location = location };
    }
}