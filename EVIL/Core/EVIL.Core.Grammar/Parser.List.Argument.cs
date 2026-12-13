namespace EVIL.Core.Grammar;

using System.Collections.Generic;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Lexical;

public partial class Parser
{
    private ArgumentListNode ArgumentList()
    {
        SourceLocation location;
        
        var openingToken = CurrentToken;
        var arguments = new List<Expression>();
        var isVariadic = false;
        
        if (CurrentToken.Type == TokenType.ElvisInvocation)
        {
            location = Match(Token.ElvisInvocation);
        }
        else
        {
            location = Match(Token.LParenthesis);
        }
        
        while (CurrentToken.Type != TokenType.RParenthesis)
        {
            switch (CurrentToken.Type)
            {
                case TokenType.EOF:
                {
                    throw new ParserException(
                        "Unexpected EOF in argument list.",
                        location
                    );
                }
                
                case TokenType.Asterisk:
                {
                    var xLocation = Match(Token.Asterisk);
                    if (CurrentToken.Type != TokenType.RParenthesis)
                    {
                        throw new ParserException(
                            "Variadic parameter specifier must reside at the end of the parameter list.",
                            xLocation
                        );
                    }

                    isVariadic = true;
                    
                    arguments.Add(
                        new ExtraArgumentsExpression(
                            true
                        ) { Location = xLocation }
                    );
                    
                    break;
                }

                default:
                {
                    arguments.Add(AssignmentExpression());
                    break;
                }
            }

            if (CurrentToken.Type == TokenType.RParenthesis)
                break;

            Match(Token.Comma, "Expected $expected or ')', got $actual");
        }
        
        var closingToken = CurrentToken;
        Match(Token.RParenthesis);

        return WithSourceRange(
            new ArgumentListNode(
                arguments,
                isVariadic
            ) { Location = location },
            openingToken,
            closingToken
        );
    }
}