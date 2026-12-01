namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private RetStatement ReturnStatement()
    {
        var location = Match(Token.Ret);

        return new RetStatement(
            CurrentToken.Type == TokenType.Semicolon 
                ? null 
                : AssignmentExpression()
        ) { Location = location };
    }
}