namespace EVIL.Core.Grammar.AST.Expressions;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.AST.Miscellaneous;

public sealed class ErrorExpression : Expression
{
    public StringConstant? ImplicitMessageConstant { get; }
    public TableExpression? UserDataTable { get; }
    public IdentifierNode? TypeIdentifier { get; }

    public ErrorExpression(
        StringConstant? implicitMessageConstant,
        TableExpression? userDataTable,
        IdentifierNode? typeIdentifier = null)
    {
        ImplicitMessageConstant = implicitMessageConstant;
        UserDataTable = userDataTable;
        TypeIdentifier = typeIdentifier;

        Reparent(
            ImplicitMessageConstant,
            UserDataTable,
            TypeIdentifier
        );
    }
}