namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private TryStatement TryStatement()
    {
        var location = Match(Token.Try);
        Statement protectedStatement = Statement();
        Statement? handlerStatement = null;
        IdentifierNode? exceptionObjectIdentifier = null;
        IdentifierNode? exceptionTypeIdentifier = null;
        
        if (CurrentToken == Token.Catch)
        {
            Match(Token.Catch);

            if (CurrentToken == Token.LParenthesis)
            {
                Match(Token.LParenthesis);
                exceptionObjectIdentifier = Identifier();

                if (CurrentToken.Type == TokenType.If)
                {
                    Match(Token.If);
                    ValidateTypeIdentifier("Invalid error type identifier.");
                    exceptionTypeIdentifier = Identifier();
                }

                Match(Token.RParenthesis);
            }

            handlerStatement = BlockStatement();
        }

        return new TryStatement(
            protectedStatement,
            exceptionObjectIdentifier,
            handlerStatement,
            exceptionTypeIdentifier
        ) { Location = location };
    }
}