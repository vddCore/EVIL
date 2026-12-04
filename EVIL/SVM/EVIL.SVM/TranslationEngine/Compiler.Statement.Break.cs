namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(BreakStatement breakStatement)
    {
        if (_loopDescent.Count == 0 || !ReferenceEquals(Loop.Chunk, Chunk))
        {
            Log.TerminateWithFatal(
                CompilerDiagnostics.UnexpectedSyntaxNode.Create(
                    GetLocation(breakStatement),
                    "break"
                )
            );
        }

        Chunk.CodeGenerator.Emit(OpCode.JUMP, Loop.EndLabel);
    }
}