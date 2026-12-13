namespace EVIL.Core.Grammar.AST.Statements;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;

public sealed class TablePatternValDeclarator : ValDeclarator
{
    public IReadOnlyList<TablePatternFieldNode> Fields { get; }

    public TablePatternValDeclarator(
        IReadOnlyList<TablePatternFieldNode> fields,
        Expression initializer
    ) : base(initializer)
    {
        Fields = [..fields];

        foreach (var field in Fields)
        {
            Reparent(field);
        }
    }
}