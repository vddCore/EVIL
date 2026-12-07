namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private EachStatement EachStatement()
    {
        var location = Match(Token.Each);
        Match(Token.LParenthesis);

        if (CurrentToken == Token.Val)
        {
            throw new ParserException(
                "Each-loop variables must be 'rw'.",
                _lexer.State.Location with { FilePath = FilePath }
            );
        }
            
        Match(Token.Rw);
        Match(Token.Val);
        var keyIdentifier = Identifier();
        IdentifierNode? valueIdentifier = null;
            
        if (CurrentToken == Token.Comma)
        {
            Match(Token.Comma);
            valueIdentifier = Identifier();
        }
            
        Match(Token.Colon);
            
        var iterable = AssignmentExpression();
            
        Match(Token.RParenthesis);
        var label = OptionalLoopLabel();

        var statement = LoopDescent(Statement);

        return new EachStatement(
            keyIdentifier,
            valueIdentifier,
            iterable,
            statement,
            label
        ) { Location = location };
    }
}