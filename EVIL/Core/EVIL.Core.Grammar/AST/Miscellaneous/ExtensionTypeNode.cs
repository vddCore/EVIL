namespace EVIL.Core.Grammar.AST.Miscellaneous;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Lexical;

public sealed class ExtensionTypeNode(Token identifierToken) 
    : AstNode
{
    public Token IdentifierToken { get; } = identifierToken;
    public string Name => IdentifierToken.Value;
}