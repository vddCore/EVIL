namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(SelfExpression selfExpression)
    {
        if (!Chunk.IsSelfAware)
        {
            Log.TerminateWithFatal(
                CompilerDiagnostics.SelfUsedInSelfUnawareFunction.Create(
                    GetLocation(CurrentLocation)
                )
            );
        }
            
        Chunk.CodeGenerator.Emit(OpCode.GETARG, 0);
    }
}