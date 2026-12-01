namespace EVIL.Core.Grammar;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Lexical;

public partial class Parser
{
    private ParameterList ParameterList()
    {
        var openingToken = CurrentToken;
        var location = Match(Token.LParenthesis);
        
        var parameters = new List<ParameterNode>();
        var hasInitializers = false;
        var preceedingComma = false;
        var hasSelf = false;
        
        if (CurrentToken.Type == TokenType.Self)
        {
            var selfLocation = Match(Token.Self);
            if (parameters.Count != 0)
            {
                throw new ParserException(
                    "`self' parameter must reside at the beginning of the parameter list.",
                    selfLocation
                );
            }

            hasSelf = true;
            
            if (CurrentToken.Type == TokenType.Comma)
                Match(Token.Comma);
        }
            
        while (CurrentToken.Type != TokenType.RParenthesis)
        {
            var rw = false;
            
            if (CurrentToken.Type == TokenType.Rw)
            {
                rw = true;
                Match(Token.Rw);
            }
                    
            ConstantExpression? initializer = null;

            var parameterIdentifier = Identifier(
                preceedingComma
                    ? "Expected $expected, got $actual."
                    : "Expected $expected or ')', got $actual."
            );

            if (CurrentToken == Token.Assign)
            {
                Match(Token.Assign);
                initializer = ConstantExpression();
                hasInitializers = true;
            }
            else
            {
                if (hasInitializers)
                {
                    throw new ParserException(
                        "Uninitialized parameters must precede default parameters.",
                        parameterIdentifier.Location
                    );
                }
            }

            parameters.Add(
                new ParameterNode(
                    parameterIdentifier,
                    rw,
                    initializer
                ) { Location = parameterIdentifier.Location }
            );

            if (CurrentToken == Token.RParenthesis)
                break;

            Match(Token.Comma, "Expected $expected or ')', got $actual");
            preceedingComma = true;
        }
        var closingToken = CurrentToken;
        Match(Token.RParenthesis);

        return WithSourceRange(
            new ParameterList(
                parameters,
                hasSelf
            ) { Location = location },
            openingToken,
            closingToken
        );
    }
}