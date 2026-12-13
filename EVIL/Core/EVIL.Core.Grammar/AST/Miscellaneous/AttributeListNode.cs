namespace EVIL.Core.Grammar.AST.Miscellaneous;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;

public sealed class AttributeListNode : AstNode
{
    public List<AttributeNode> Attributes { get; }

    public AttributeListNode(List<AttributeNode> attributes)
    {
        Attributes = attributes;
        Reparent(Attributes);
    }
}