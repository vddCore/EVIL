namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(SkipStatement skipStatement)
    {
        if (_loopDescent.Count == 0 || !ReferenceEquals(Loop.Chunk, Chunk))
        {
            Log.TerminateWithFatal(
                CompilerDiagnostics.UnexpectedSyntaxNode.Create(
                    GetLocation(skipStatement),
                    "skip"
                )
            );
        }

        Chunk.CodeGenerator.Emit(OpCode.JUMP, Loop.StartLabel);
    }
}