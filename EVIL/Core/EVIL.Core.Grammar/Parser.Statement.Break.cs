namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private BreakStatement BreakStatement()
    {
        if (_loopDescent == 0)
        {
            throw new ParserException(
                "Unexpected 'break' outside of a loop.", 
                _lexer.State.Location with { FilePath = FilePath }
            );
        }
            
        var location = Match(Token.Break);
        
        var label = CurrentToken.Type == TokenType.Identifier 
            ? Identifier()
            : null;

        return new BreakStatement(label) { Location = location };
    }
}