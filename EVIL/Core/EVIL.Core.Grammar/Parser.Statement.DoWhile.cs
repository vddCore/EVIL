namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private DoWhileStatement DoWhileStatement()
    {
        var location = Match(Token.Do);
        var label = OptionalLoopLabel();
        var statements = LoopDescent(Statement);
            
        Match(Token.While);
        Match(Token.LParenthesis);
        var conditionExpression = AssignmentExpression();
        Match(Token.RParenthesis);

        return new DoWhileStatement(
            conditionExpression,
            statements,
            label
        ) { Location = location };
    }
}