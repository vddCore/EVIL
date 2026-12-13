namespace EVIL.Core.Grammar.AST.Expressions;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;

public sealed class InvocationExpression : Expression
{
    public Expression Callee { get; }
    public ArgumentListNode ArgumentList { get; }
    public bool IsConditional { get; }

    public InvocationExpression(
        Expression callee,
        ArgumentListNode argumentList,
        bool isConditional = false)
    {
        Callee = callee;
        ArgumentList = argumentList;
        IsConditional = isConditional;

        Reparent(Callee);
        Reparent(ArgumentList);
    }
}
