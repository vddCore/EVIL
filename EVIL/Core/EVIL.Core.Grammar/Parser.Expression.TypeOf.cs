namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private TypeOfExpression TypeOfExpression()
    {
        var location = Match(Token.TypeOf);
        var isNative = false;
        
        if (CurrentToken.Type == TokenType.LogicalNot)
        {
            Match(Token.LogicalNot);
            isNative = true;
        }
        
        Match(Token.LParenthesis);
        
        AstNode target = !isNative
                  && CurrentToken.Type == TokenType.ExtensionTypeCode
                  && _lexer.PeekToken(1).Type == TokenType.LessThan
            ? ParseExtensionTypeReference()
            : AssignmentExpression();
        
        Match(Token.RParenthesis);

        return new TypeOfExpression(
            target,
            isNative
        ) { Location = location };
    }
}