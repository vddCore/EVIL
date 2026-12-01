namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(UnaryExpression unaryExpression)
    {
        Visit(unaryExpression.Right);

        if (unaryExpression.Type != UnaryOperationType.Plus)
        {
            Chunk.CodeGenerator.Emit(
                unaryExpression.Type switch
                {
                    UnaryOperationType.Minus => OpCode.ANEG,
                    UnaryOperationType.Length => OpCode.LENGTH,
                    UnaryOperationType.BitwiseNot => OpCode.BNOT,
                    UnaryOperationType.LogicalNot => OpCode.LNOT,
                    UnaryOperationType.ToString => OpCode.TOSTRING,
                    UnaryOperationType.ToNumber => OpCode.TONUMBER,
                    _ => Log.TerminateWithInternalFailure(
                        CompilerDiagnostics.InternalCompilerError.Create(
                            GetLocation(CurrentLocation),
                            $"Invalid unary operation type '{unaryExpression.Type}'."
                        ),
                        dummyReturn: OpCode.NOOP
                    )
                }
            );
        }
    }
}