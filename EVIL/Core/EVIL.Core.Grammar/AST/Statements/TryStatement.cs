namespace EVIL.Core.Grammar.AST.Statements;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;

public class TryStatement : Statement
{
    public Statement InnerStatement { get; }
    public IdentifierNode? HandlerExceptionLocal { get; }
    public IdentifierNode? HandlerExceptionTypeIdentifier { get; }
    public Statement? HandlerStatement { get; }

    public TryStatement(
        Statement innerStatement,
        IdentifierNode? handlerExceptionLocal, 
        Statement? handlerStatement,
        IdentifierNode? handlerExceptionTypeIdentifier = null)
    {
        InnerStatement = innerStatement;
        HandlerExceptionLocal = handlerExceptionLocal;
        HandlerStatement = handlerStatement;
        HandlerExceptionTypeIdentifier = handlerExceptionTypeIdentifier;
            
        Reparent(
            InnerStatement,
            HandlerExceptionLocal,
            HandlerExceptionTypeIdentifier,
            HandlerStatement
        );
    }
}