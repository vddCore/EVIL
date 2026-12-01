namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Lexical;

public partial class Parser
{
    private SelfFnExpression SelfFnExpression()
    {
        var location = Match(Token.Self);
        Match(Token.DoubleColon);
        Match(Token.Fn);

        ParameterList? parameterList = null;
        if (CurrentToken == Token.LParenthesis)
        {
            parameterList = ParameterList();
        }

        Statement statement;
        if (CurrentToken == Token.LBrace)
        {
            statement = FunctionDescent(BlockStatement);
        }
        else if (CurrentToken == Token.RightArrow)
        {
            statement = FunctionDescent(ExpressionBodyStatement);
        }
        else
        {
            throw new ParserException(
                $"Expected '{{' or '->', found '{CurrentToken.Value}',",
                _lexer.State.Location with { FilePath = FilePath }
            );
        }

        return new SelfFnExpression(
            parameterList,
            statement
        ) { Location = location };
    }
}