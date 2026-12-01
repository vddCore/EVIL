namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private SelfInvocationExpression SelfInvocationExpression(Expression indexable)
    {
        var startToken = CurrentToken;
        var isConditional = false;

        if (CurrentToken.Type == TokenType.SafeColon)
        {
            Match(Token.SafeColon);
            isConditional = true;
        }
        else
        {
            Match(Token.Colon);
        }
        
        var identifier = Identifier();
        var argumentList = ArgumentList();

        var argumentLocation = argumentList.Location;
        var startLocation = startToken.Location with
        {
            FilePath = FilePath 
                    ?? startToken.Location.FilePath
        };
        
        var location = startLocation with
        {
            EndLine = argumentLocation.EndLine,
            EndColumn = argumentLocation.EndColumn,
            Length = argumentLocation.Offset + argumentLocation.Length - startLocation.Offset
        };

        return WithSourceRange(
            new SelfInvocationExpression(
                indexable,
                identifier,
                argumentList,
                isConditional
            ) { Location = location },
            location
        );
    }
}
