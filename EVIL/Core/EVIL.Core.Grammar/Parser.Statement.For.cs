namespace EVIL.Core.Grammar;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private ForStatement ForStatement()
    {
        var location = Match(Token.For);
        List<Statement> assignments;
        Expression condition;
        List<Statement> iterationStatements;

        Match(Token.LParenthesis);
        {
            assignments = ForDeclarationList();
            Match(Token.Semicolon);

            condition = AssignmentExpression();
            Match(Token.Semicolon);

            iterationStatements = ForStatementList();
        }
        Match(Token.RParenthesis);
        
        var label = OptionalLoopLabel();

        var statements = LoopDescent(
            Statement
        );

        return new ForStatement(
            assignments,
            condition,
            iterationStatements,
            statements,
            label
        ) { Location = location };
    }

    private List<Statement> ForDeclarationList()
    {
        var nodes = new List<Statement>
        {
            ForDeclaration()
        };

        while (CurrentToken.Type == TokenType.Comma)
        {
            Match(Token.Comma);
            nodes.Add(ForDeclaration());
        }

        return nodes;
    }

    private Statement ForDeclaration()
    {
        var token = CurrentToken;

        if (token.Type == TokenType.Val)
        {
            throw new ParserException(
                "For-loop `val' declarators must be `rw'.",
                _lexer.State.Location with { FilePath = FilePath }
            );
        }
            
        if (token.Type == TokenType.Rw)
        {
            return ReadWriteValStatement();
        }

        if (token.Type == TokenType.Identifier)
        {
            return new ExpressionStatement(
                AssignmentExpression()
            );
        }

        throw new ParserException(
            "Expected a variable definition or an expression.", 
            _lexer.State.Location with { FilePath = FilePath }
        );
    }

    private List<Statement> ForStatementList()
    {
        var list = new List<Statement>
        {
            new ExpressionStatement(
                AssignmentExpression()
            )
        };

        while (CurrentToken.Type == TokenType.Comma)
        {
            Match(Token.Comma);
            
            list.Add(
                new ExpressionStatement(
                    AssignmentExpression()
                )
            );
        }

        return list;
    }
}