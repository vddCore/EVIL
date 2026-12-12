namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private ExtensionTypeReferenceExpression ParseExtensionTypeReference()
    {
        var startToken = CurrentToken;
        
        Match(Token.ExtensionTypeCode);
        Match(Token.LessThan);

        var identifierToken = CurrentToken;
        ValidateTypeIdentifier("Invalid dynamic value extension type name.");
        Match(Token.Identifier);
        var endToken = CurrentToken;
        Match(Token.GreaterThan);

        return WithSourceRange(
            new ExtensionTypeReferenceExpression(identifierToken),
            startToken,
            endToken
        );
    }

    private void ValidateTypeIdentifier(string errorMessage)
    {
        var identifierToken = CurrentToken;
        
        if (identifierToken.Type != TokenType.Identifier
            || !IsValidExtensionTypeName(identifierToken.Value))
        {
            throw new ParserException(
                errorMessage,
                identifierToken.Location with { FilePath = FilePath ?? identifierToken.Location.FilePath }
            );
        }

    }

    private static bool IsValidExtensionTypeName(string value)
    {
        if (value.Length == 0 || !char.IsAsciiLetter(value[0]))
        {
            return false;
        }

        for (var index = 1; index < value.Length; index++)
        {
            if (!char.IsAsciiLetter(value[index]) 
                && !char.IsAsciiDigit(value[index]))
            {
                return false;
            }
        }

        return true;
    }
}