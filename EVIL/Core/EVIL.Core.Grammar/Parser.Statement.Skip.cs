namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private SkipStatement SkipStatement()
    {
        if (_loopDescent == 0)
        {
            throw new ParserException(
                "Unexpected 'skip' outside of a loop.",
                _lexer.State.Location with { FilePath = FilePath }
            );
        }

        var location = Match(Token.Skip);
        
        var label = CurrentToken.Type == TokenType.Identifier 
            ? Identifier()
            : null;
        
        return new SkipStatement(label) { Location = location };
    }
}