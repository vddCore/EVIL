namespace EVIL.Core.Grammar.AST.Expressions;

using EVIL.Core.Grammar.AST.Base;

public sealed class TypeOfExpression : Expression
{
    public AstNode Target { get; }
    public bool IsNative { get; }

    public TypeOfExpression(AstNode target, bool isNative)
    {
        Target = target;
        IsNative = isNative;
        
        Reparent(Target);
    }
}