namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private Expression CoalescingExpression()
    {
        var node = LogicalOrExpression();

        if (CurrentToken == Token.DoubleQuestionMark)
        {
            var location = Match(Token.DoubleQuestionMark);
            
            if (CurrentToken == Token.Throw)
            {
                return new CoalescingExpression(
                    node,
                    ThrowStatement()
                ) { Location = location };
            }

            return new CoalescingExpression(
                node,
                AssignmentExpression()
            ) { Location = location };
        }
            
        return node;
    }
}