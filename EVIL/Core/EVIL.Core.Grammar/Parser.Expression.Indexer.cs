namespace EVIL.Core.Grammar;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private IndexerExpression IndexerExpression(Expression indexable, bool createTableIfNonExistent)
    {
        var startToken = CurrentToken;
        var endToken = startToken;
        SourceLocation location;
        Expression? keyExpression = null;
        Expression? startExpression = null;
        Expression? endExpression = null;
        
        var isRange = false;
        var isFromEndIndex = false;
        var startIsFromEnd = false;
        var endIsFromEnd = false;
        var isConditional = false;

        if (CurrentToken.Type is TokenType.Dot or TokenType.Elvis)
        {
            switch (CurrentToken.Type)
            {
                case TokenType.Dot:
                    location = Match(Token.Dot);
                    break;

                case TokenType.Elvis:
                    location = Match(Token.Elvis);
                    isConditional = true;
                    break;

                default:
                    throw new ParserException(
                        $"Unexpected token '{CurrentToken}'.",
                        CurrentToken.Location with { FilePath = FilePath }
                    );
            }

            endToken = CurrentToken;
            var identifier = Identifier();
            
            keyExpression = WithSourceRange(
                new StringConstant(
                    identifier.Name,
                    false
                ) { Location = identifier.Location },
                endToken,
                endToken
            );
        }
        else if (CurrentToken.Type is TokenType.LBracket or TokenType.ElvisArray)
        {
            switch (CurrentToken.Type)
            {
                case TokenType.LBracket:
                    location = Match(Token.LBracket);
                    break;

                case TokenType.ElvisArray:
                    location = Match(Token.ElvisArray);
                    isConditional = true;
                    break;

                default:
                    throw new ParserException(
                        $"Unexpected token '{CurrentToken}'.",
                        CurrentToken.Location with { FilePath = FilePath }
                    );
            }

            if (CurrentToken.Type == TokenType.Range)
            {
                Match(Token.Range);
                
                isRange = true;

                if (CurrentToken.Type != TokenType.RBracket)
                {
                    (endExpression, endIsFromEnd) = ParseIndexerBound();
                }
            }
            else
            {
                var (firstExpression, firstIsFromEnd) = ParseIndexerBound();

                if (CurrentToken.Type == TokenType.Range)
                {
                    Match(Token.Range);
                    
                    isRange = true;
                    startExpression = firstExpression;
                    startIsFromEnd = firstIsFromEnd;

                    if (CurrentToken.Type != TokenType.RBracket)
                    {
                        (endExpression, endIsFromEnd) = ParseIndexerBound();
                    }
                }
                else if (firstIsFromEnd)
                {
                    startExpression = firstExpression;
                    isFromEndIndex = true;
                }
                else
                {
                    keyExpression = firstExpression;
                }
            }

            if (createTableIfNonExistent && (isRange || isFromEndIndex))
            {
                throw new ParserException(
                    "Range and from-end indexers cannot define indexed functions.",
                    location
                );
            }

            endToken = CurrentToken;
            Match(Token.RBracket);

            if ((isRange || isFromEndIndex)
                && (_assignmentOperators.Contains(CurrentToken.Type) 
                    || CurrentToken.Type is TokenType.Increment or TokenType.Decrement))
            {
                throw new ParserException(
                    "Range and from-end indexers are not assignable.",
                    CurrentToken.Location with { FilePath = FilePath }
                );
            }
        }
        else
        {
            throw new ParserException(
                $"Unexpected token '{CurrentToken}'.",
                CurrentToken.Location with { FilePath = FilePath }
            );
        }

        return WithSourceRange(
            new IndexerExpression(
                indexable, 
                keyExpression,
                startExpression,
                endExpression,
                isRange,
                isFromEndIndex,
                startIsFromEnd,
                endIsFromEnd,
                isConditional,
                CurrentToken.Type == TokenType.Assign,
                createTableIfNonExistent
            ) { Location = location },
            startToken,
            endToken
        );
    }

    private (Expression Expression, bool IsFromEnd) ParseIndexerBound()
    {
        var isFromEnd = CurrentToken.Type == TokenType.Length;
        if (isFromEnd)
        {
            Match(Token.Length);
        }

        var expression = AssignmentExpression();
        if (expression is NilConstant)
        {
            throw new ParserException(
                "'nil' is not a valid indexer expression.",
                expression.Location
            );
        }

        return (expression, isFromEnd);
    }
}