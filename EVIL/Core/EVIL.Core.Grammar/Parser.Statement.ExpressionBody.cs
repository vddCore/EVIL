namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private ExpressionBodyStatement ExpressionBodyStatement()
    {
        var location = Match(Token.RightArrow);
        
        return new ExpressionBodyStatement(
            AssignmentExpression()
        ) { Location = location };
    }
}