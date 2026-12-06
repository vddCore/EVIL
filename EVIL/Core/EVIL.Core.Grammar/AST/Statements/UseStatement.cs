namespace EVIL.Core.Grammar.AST.Statements;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;

public sealed class UseStatement : Statement
{
    public string Specifier { get; }
    public IdentifierNode? Alias { get; }

    public UseStatement(string specifier, IdentifierNode? alias)
    {
        Specifier = specifier;
        Alias = alias;

        Reparent(Alias);
    }
}