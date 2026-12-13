namespace EVIL.Core.Grammar;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Lexical;

public partial class Parser
{
    private AttributeListNode AttributeList()
    {
        if (_functionDescent > 0)
        {
            throw new ParserException(
                "Attributes are only valid for top-level functions.",
                _lexer.State.Location with { FilePath = FilePath }
            );
        }

        var attributes = new List<AttributeNode>();
        var location = Match(Token.AttributeList);
        
        while (true)
        {
            attributes.Add(Attribute());

            if (CurrentToken != Token.Semicolon)
                break;

            Match(Token.Semicolon);
        }
            
        Match(Token.RBracket);

        return new AttributeListNode(
            attributes
        ) { Location = location };
    }
}