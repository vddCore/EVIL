namespace EVIL.SVM.TranslationEngine;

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
}