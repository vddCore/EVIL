namespace EVIL.Core.Grammar;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Lexical;

public partial class Parser
{
    private ByExpression ByExpression()
    {
        var byToken = CurrentToken;
        var location = Match(Token.By);
        var qualifier = AssignmentExpression();
        Match(Token.LBrace);

        var arms = new List<ByArmNode>();
        AstNode? elseArm = null;

        while (true)
        {
            if (CurrentToken.Type == TokenType.EOF)
            {
                throw new ParserException(
                    "Unexpected EOF in a by-expression.",
                    CurrentToken.Location with { FilePath = FilePath }
                );
            }

            var armToken = CurrentToken;
            var armLocation = armToken.Location with { FilePath = FilePath };

            if (CurrentToken.Type == TokenType.RBrace)
            {
                if (arms.Count == 0)
                {
                    throw new ParserException(
                        "Empty by-expressions are not allowed.",
                        byToken.Location with { FilePath = FilePath }
                    );
                }
            }

            if (CurrentToken.Type == TokenType.Else)
            {
                if (arms.Count == 0)
                {
                    throw new ParserException(
                        "'else' is illegal with no selector arms specified.",
                        armToken.Location with { FilePath = FilePath }
                    );
                }

                Match(Token.Else);
                Match(Token.Colon);

                if (CurrentToken.Type == TokenType.Throw)
                {
                    elseArm = ThrowStatement();
                }
                else
                {
                    elseArm = AssignmentExpression();
                }


                if (CurrentToken.Type != TokenType.RBrace)
                {
                    throw new ParserException(
                        "'else' arm must be specified at the end of selector list.",
                        armToken.Location with { FilePath = FilePath }
                    );
                }

                break;
            }
            else
            {
                var selector = AssignmentExpression();
                var deepEquality = false;

                switch (CurrentToken.Type)
                {
                    case TokenType.RightArrow:
                    {
                        Match(Token.RightArrow);
                        deepEquality = false;
                        break;
                    }

                    case TokenType.Associate:
                    {
                        Match(Token.Associate);
                        deepEquality = true;
                        break;
                    }

                    default:
                    {
                        throw new ParserException(
                            $"Expected '->' or '=>', found '{CurrentToken.Value}'.",
                            CurrentToken.Location with { FilePath = FilePath }
                        );
                    }
                }

                AstNode valueArm;
                if (CurrentToken.Type == TokenType.Throw)
                {
                    valueArm = ThrowStatement();
                }
                else
                {
                    valueArm = AssignmentExpression();
                }

                arms.Add(
                    new ByArmNode(
                        selector, 
                        valueArm,
                        deepEquality
                    ) { Location = armLocation }
                );
            }

            if (CurrentToken.Type == TokenType.RBrace)
            {
                break;
            }

            Match(Token.Comma);
        }

        var closingBraceToken = CurrentToken;
        Match(Token.RBrace);

        return WithSourceRange(
            new ByExpression(
                qualifier,
                arms,
                elseArm
            ) { Location = location },
            byToken,
            closingBraceToken
        );
    }
}