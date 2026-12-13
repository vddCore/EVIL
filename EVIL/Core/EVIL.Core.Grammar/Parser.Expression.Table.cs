namespace EVIL.Core.Grammar;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Lexical;

public partial class Parser
{
    private TableExpression TableExpression()
    {
        var openingToken = CurrentToken;
        var location = Match(Token.LBrace);
        var initializers = new List<AstNode>();

        var keyed = false;

        while (CurrentToken.Type != TokenType.RBrace)
        {
            if (initializers.Count == 0)
            {
                if (CurrentToken.Type == TokenType.LBracket 
                    || _lexer.PeekToken(1) == Token.Associate 
                    || CurrentToken.Type == TokenType.Identifier 
                    && _lexer.PeekToken(1) == Token.Colon 
                    || IsSpreadToken())
                {
                    keyed = true;
                }
            }

            if (keyed)
            {
                if (IsSpreadToken())
                {
                    initializers.Add(TableSpreadExpression());
                }
                else
                {
                    Expression key, value;

                    if (CurrentToken.Type == TokenType.LBracket)
                    {
                        key = ComputedKeyExpression();

                        if (key is NilConstant)
                        {
                            throw new ParserException(
                                "'nil' is not a valid key expression.",
                                key.Location
                            );
                        }

                        Match(Token.Associate);
                        value = AssignmentExpression();
                    }
                    else
                    {
                        if (CurrentToken.Type == TokenType.Identifier)
                        {
                            var keyIdentifier = Identifier();

                            if (CurrentToken == Token.Colon)
                            {
                                Match(Token.Colon);
                                
                                key = new StringConstant(
                                    keyIdentifier.Name, 
                                    false
                                ) { Location = keyIdentifier.Location };
                            }
                            else
                            {
                                throw new ParserException(
                                    "Identifier-style keys must be followed by a colon.",
                                    CurrentToken.Location with { FilePath = FilePath }
                                );
                            }
                        }
                        else
                        {
                            key = ConstantExpression();
                            Match(Token.Associate);
                        }

                        if (CurrentToken == Token.Self && _lexer.PeekToken(1) == Token.DoubleColon)
                        {
                            value = SelfFnExpression();
                        }
                        else
                        {
                            value = AssignmentExpression();
                        }
                    }

                    initializers.Add(
                        new KeyValuePairNode(
                            key,
                            value
                        )
                    );
                }
            }
            else
            {
                if (IsSpreadToken())
                {
                    initializers.Add(TableSpreadExpression());
                }
                else if (CurrentToken == Token.Self)
                {
                    initializers.Add(SelfFnExpression());
                }
                else
                {
                    initializers.Add(AssignmentExpression());
                }
            }

            if (CurrentToken.Type == TokenType.RBrace)
                break;

            Match(Token.Comma);
        }

        var closingToken = CurrentToken;
        Match(Token.RBrace);
        
        return WithSourceRange(
            new TableExpression(
                initializers,
                keyed
            ) { Location = location },
            openingToken,
            closingToken
        );
    }

    private bool IsSpreadToken()
    {
        if (CurrentToken.Type == TokenType.SafeSpread)
        {
            return true;
        }

        if (CurrentToken.Type == TokenType.Ellipsis)
        {
            var nextType = _lexer.PeekToken(1).Type;
            
            return nextType != TokenType.RBrace
                && nextType != TokenType.Comma
                && nextType != TokenType.LBracket;
        }

        return false;
    }

    private TableSpreadExpression TableSpreadExpression()
    {
        var isNilTolerant = CurrentToken.Type == TokenType.SafeSpread;
        
        var location = Match(CurrentToken);
        var target = AssignmentExpression();

        return new TableSpreadExpression(
            target,
            isNilTolerant
        ) { Location = location };
    }

    private Expression ComputedKeyExpression()
    {
        Match(Token.LBracket);
        var computedKey = AssignmentExpression();
        Match(Token.RBracket);

        return computedKey;
    }
}