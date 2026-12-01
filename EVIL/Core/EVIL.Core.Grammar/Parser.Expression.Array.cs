namespace EVIL.Core.Grammar;

using System.Collections.Generic;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private ArrayExpression ArrayExpression()
    {
        var openingToken = CurrentToken;
        var closingToken = openingToken;
        SourceLocation location;
        Expression? sizeExpression = null;
        var expressions = new List<Expression>();
        
        if (CurrentToken.Type == TokenType.Array)
        {
            location = Match(Token.Array);
            if (CurrentToken == Token.LParenthesis)
            {
                Match(Token.LParenthesis);

                if (CurrentToken != Token.RParenthesis)
                {
                    sizeExpression = AssignmentExpression();
                }

                closingToken = CurrentToken;
                Match(Token.RParenthesis);
            }

            if (CurrentToken == Token.LBrace)
            {
                Match(Token.LBrace);
                while (CurrentToken != Token.RBrace)
                {
                    expressions.Add(AssignmentExpression());

                    if (CurrentToken == Token.RBrace)
                    {
                        break;
                    }

                    Match(
                        Token.Comma,
                        "Expected '$expected' or '}', got '$actual'."
                    );
                }

                closingToken = CurrentToken;
                Match(Token.RBrace);
            }
            else
            {
                if (sizeExpression == null)
                {
                    throw new ParserException(
                        "Inferred array size requires an array initializer.",
                        CurrentToken.Location with { FilePath = FilePath }
                    );
                }
            }
        }
        else if (CurrentToken.Type == TokenType.LBracket)
        {
            location = Match(Token.LBracket);
            while (CurrentToken != Token.RBracket)
            {
                expressions.Add(AssignmentExpression());

                if (CurrentToken == Token.RBracket)
                {
                    break;
                }

                Match(
                    Token.Comma,
                    "Expected '$expected' or ']', got '$actual'."
                );
            }

            closingToken = CurrentToken;
            Match(Token.RBracket);
        }
        else
        {
            throw new ParserException(
                $"Unexpected token '{CurrentToken}'.",
                CurrentToken.Location with { FilePath = FilePath }
            );
        }

        return WithSourceRange(
            new ArrayExpression(
                sizeExpression,
                expressions
            ) { Location = location },
            openingToken,
            closingToken
        );
    }
}