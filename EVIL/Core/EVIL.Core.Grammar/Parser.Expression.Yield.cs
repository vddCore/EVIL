namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private YieldExpression YieldExpression()
    {
        var location = Match(Token.Yield);
        var invocation = PostfixExpression();

        if (invocation is not (AST.Expressions.InvocationExpression or AST.Expressions.SelfInvocationExpression))
        {
            throw new ParserException(
                $"Expected function invocation after 'yield', found '{invocation.GetType().Name}'.",
                invocation.Location
            );
        }

        return new YieldExpression(
            invocation
        ) { Location = location };
    }
}