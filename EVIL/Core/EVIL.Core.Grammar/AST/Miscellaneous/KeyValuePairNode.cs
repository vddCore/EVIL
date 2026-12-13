namespace EVIL.Core.Grammar.AST.Miscellaneous;

using EVIL.Core.Grammar.AST.Base;

public sealed class KeyValuePairNode : AstNode
{
    public AstNode KeyNode { get; }
    public AstNode ValueNode { get; }

    public KeyValuePairNode(AstNode keyNode, AstNode valueNode)
    {
        KeyNode = keyNode;
        ValueNode = valueNode;

        Reparent(KeyNode, ValueNode);
    }
}