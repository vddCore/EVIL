namespace EVIL.Core.Grammar.AST.Miscellaneous;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;

public sealed class ArgumentListNode : AstNode
{
    public List<Expression> Arguments { get; }
    public bool IsVariadic { get; }

    public ArgumentListNode(List<Expression> arguments, bool isVariadic)
    {
        Arguments = arguments;
        IsVariadic = isVariadic;
            
        Reparent(Arguments);
    }
}