namespace EVIL.Core.Grammar.AST.Expressions;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Lexical;

public sealed class ExtensionTypeReferenceExpression(Token identifierToken) 
    : Expression
{
    public Token IdentifierToken { get; } = identifierToken;
    public string Name => IdentifierToken.Value;
}