namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private WhileStatement WhileStatement()
    {
        var location = Match(Token.While);
        Match(Token.LParenthesis);
        var condition = AssignmentExpression();
        Match(Token.RParenthesis);
        var label = OptionalLoopLabel();

        var statement = LoopDescent(Statement);
            
        return new WhileStatement(
            condition,
            statement,
            label
        ) { Location = location };
    }
}