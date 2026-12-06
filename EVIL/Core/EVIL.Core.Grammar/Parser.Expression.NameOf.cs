namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private NameOfExpression NameOfExpression()
    {
        var startToken = CurrentToken;
        Match(Token.NameOf);
        var suppressWarning = false;

        if (CurrentToken.Type == TokenType.LogicalNot)
        {
            Match(Token.LogicalNot);
            suppressWarning = true;
        }

        Match(Token.LParenthesis);

        var root = Identifier();
        var name = root.Name;

        while (CurrentToken.Type == TokenType.Dot)
        {
            Match(Token.Dot);
            name = Identifier().Name;
        }

        var endToken = CurrentToken;
        Match(Token.RParenthesis);

        return WithSourceRange(
            new NameOfExpression(
                root.Name,
                name,
                suppressWarning,
                root.Location
            ),
            startToken,
            endToken
        );
    }
}