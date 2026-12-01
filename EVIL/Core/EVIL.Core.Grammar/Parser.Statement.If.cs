namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private IfStatement IfStatement()
    {
        var location = Match(Token.If);
        Match(Token.LParenthesis);

        var expression = AssignmentExpression();

        Match(Token.RParenthesis);

        var node = new IfStatement { Location = location };
        node.AddCondition(expression);

        if (CurrentToken == Token.RightArrow)
        {
            node.AddStatement(ExpressionBodyStatement());
            Match(Token.Semicolon);
        }
        else
        {
            node.AddStatement(Statement());
        }

        while (CurrentToken.Type is TokenType.Elif or TokenType.Else)
        {
            switch (CurrentToken.Type)
            {
                case TokenType.Elif:
                {
                    Match(Token.Elif);
                    Match(Token.LParenthesis);

                    expression = AssignmentExpression();

                    Match(Token.RParenthesis);
                    node.AddCondition(expression);
                    if (CurrentToken == Token.RightArrow)
                    {
                        node.AddStatement(
                            ExpressionBodyStatement()
                        );
                        
                        Match(Token.Semicolon);
                    }
                    else
                    {
                        node.AddStatement(
                            Statement()
                        );
                    }

                    break;
                }
                
                case TokenType.Else:
                {
                    Match(Token.Else);
                    if (CurrentToken == Token.RightArrow)
                    {
                        node.SetElseBranch(ExpressionBodyStatement());
                        Match(Token.Semicolon);
                    }
                    else
                    {
                        node.SetElseBranch(Statement());
                    }

                    break;
                }

                default:
                {
                    throw new ParserException(
                        $"Expected '}}' or 'else' or 'elif', got '{CurrentToken.Value}'",
                        _lexer.State.Location with { FilePath = FilePath }
                    );
                }
            }
        }

        return node;
    }
}