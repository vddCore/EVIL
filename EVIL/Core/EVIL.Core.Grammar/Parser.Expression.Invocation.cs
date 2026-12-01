namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private InvocationExpression InvocationExpression(Expression callee)
    {
        var location = _lexer.State.Location with { FilePath = FilePath };
        var isConditional = CurrentToken.Type == TokenType.ElvisInvocation;

        if (callee is NilConstant)
        {
            throw new ParserException(
                "'nil' is not a valid invocation target.",
                callee.Location
            );
        }

        var argumentList = ArgumentList();            
        var expr = new InvocationExpression(
            callee,
            argumentList,
            isConditional
        )  { Location = location };

        return WithSourceRange(
            expr, 
            argumentList.Location with { FilePath = FilePath }
        );
    }
}
