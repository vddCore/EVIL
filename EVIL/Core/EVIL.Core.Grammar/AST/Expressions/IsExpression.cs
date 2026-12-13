namespace EVIL.Core.Grammar.AST.Expressions;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.AST.Miscellaneous;

public sealed class IsExpression : Expression
{
    public Expression Target { get; }
    public TypeCodeConstant Type { get; }
    public StringConstant? ManagedTypeName { get; }
    public ExtensionTypeNode? ExtensionTypeReference { get; }
    public bool Invert { get; }
    
    public bool IsManagedTypeCheck
        => ManagedTypeName is not null || ExtensionTypeReference is not null;

    public IsExpression(
        Expression target,
        TypeCodeConstant type,
        StringConstant? managedTypeName,
        ExtensionTypeNode? extensionTypeReference,
        bool invert
    )
    {
        Target = target;
        Type = type;
        ManagedTypeName = managedTypeName;
        ExtensionTypeReference = extensionTypeReference;
        Invert = invert;

        Reparent(
            Target,
            Type,
            ManagedTypeName,
            ExtensionTypeReference
        );
    }
}