namespace EVIL.Core.Grammar;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private Statement FnStatement()
    {
        AttributeListNode? attributeList = null;

        while (CurrentToken == Token.AttributeList)
        {
            attributeList = AttributeList();
        }

        var location = SourceLocation.None;
        var isLocalDefinition = false;
        if (CurrentToken == Token.Loc)
        {
            location = Match(Token.Loc);
            isLocalDefinition = true;
                
            Match(Token.Fn);
        }
        else
        {
            location = Match(Token.Fn);
        }

        if (_functionDescent > 0 && !isLocalDefinition)
        {
            throw new ParserException(
                "Global function definitions may only appear outside of any other functions.",
                location
            );
        }

        var isSelfTargeting = false;
        AstNode? primaryTarget = null;            
        IdentifierNode? secondaryIdentifier = null;

        switch (CurrentToken.Type)
        {
            case TokenType.Identifier 
            when _lexer.PeekToken(1).Type == TokenType.Dot:
            {
                if (!isLocalDefinition)
                {
                    throw new ParserException(
                        "`loc' specifier is required for indexed function definitions.",
                        location
                    );
                }
                    
                Expression expression = SymbolReferenceExpression();
                    
                while (CurrentToken.Type == TokenType.Dot)
                {
                    expression = IndexerExpression(
                        expression,
                        true
                    );
                }

                primaryTarget = expression;
                break;
            }

            case TokenType.Identifier:
            {
                primaryTarget = Identifier();
                break;
            }

            case TokenType.Self:
            {
                primaryTarget = SelfExpression();
                isSelfTargeting = true;
                break;
            }
        }

        if (isSelfTargeting || CurrentToken.Type == TokenType.DoubleColon)
        {
            Match(Token.DoubleColon);
                
            if (!isLocalDefinition)
            {
                throw new ParserException(
                    "`loc' specifier is required for targeted function definitions.",
                    location
                );
            }
                
            secondaryIdentifier = Identifier();
        }

        ParameterList? parameterList = null;
        if (CurrentToken == Token.LParenthesis)
        {
            parameterList = ParameterList();
        }

        Statement statement;
        if (CurrentToken == Token.LBrace)
        {
            statement = FunctionDescent(
                BlockStatement
            );
        }
        else if (CurrentToken == Token.RightArrow)
        {
            statement = FunctionDescent(
                ExpressionBodyStatement
            );
            
            Match(Token.Semicolon);
        }
        else
        {
            throw new ParserException(
                $"Expected '{{' or '->', found '{CurrentToken.Value}',",
                _lexer.State.Location with { FilePath = FilePath }
            );
        }

        if (secondaryIdentifier == null)
        {
            return primaryTarget switch
            {
                IdentifierNode identifierNode => new FnStatement(
                    identifierNode,
                    attributeList, 
                    parameterList,
                    statement,
                    isLocalDefinition
                ) { Location = location },
                
                IndexerExpression indexerExpression => new FnIndexedStatement(
                    indexerExpression, 
                    attributeList,
                    parameterList,
                    statement
                ) { Location = location },
                
                _ => throw new ParserException(
                    $"Found an unsupported primary target node {primaryTarget!.GetType().FullName}",
                    location
                )
            };
        }
        else
        {
            return new FnTargetedStatement(
                primaryTarget!,
                secondaryIdentifier,
                attributeList,
                parameterList,
                statement
            ) { Location = location };
        }
    }
}