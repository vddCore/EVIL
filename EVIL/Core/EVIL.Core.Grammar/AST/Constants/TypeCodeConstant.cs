namespace EVIL.Core.Grammar.AST.Constants;

using EVIL.Core.Grammar.AST.Base;

public class TypeCodeConstant(DynamicValueTypeCode value) 
    : ConstantExpression
{
    public DynamicValueTypeCode Value { get; } = value;
}