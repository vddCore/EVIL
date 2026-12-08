namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Statements;

public partial class Compiler
{
    protected override void Visit(AstNode node)
    {
        CurrentLocation = node.Location with { FilePath = CurrentFileName };

        if (node is Statement stmt and not BlockStatement)
        {
            MarkStatementBoundary(stmt);
        }

        base.Visit(node);
    }

    private SourceLocation? GetFunctionExitLocation(Statement statement)
    {
        if (statement is not BlockStatement block || block.Location.EndLine <= 0)
        {
            return null;
        }

        var location = GetLocation(block);
        return location with
        {
            Line = location.EndLine,
            Column = location.EndColumn
        };
    }
}