namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(RetryStatement retryStatement)
    {
        if (_blockProtectors.Count == 0 || !ReferenceEquals(BlockProtector.Chunk, Chunk))
        {
            Log.TerminateWithFatal(
                CompilerDiagnostics.UnexpectedSyntaxNode.Create(
                    GetLocation(retryStatement),
                    "retry"
                )
            );
        }
        
        Chunk.CodeGenerator.Emit(
            OpCode.RETRY,
            BlockProtector.RegionId
        );
    }
}