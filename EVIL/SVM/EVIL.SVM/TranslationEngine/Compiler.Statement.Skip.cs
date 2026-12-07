namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(SkipStatement skipStatement)
    {
        var loop = ResolveLoop(
            skipStatement.Label,
            skipStatement,
            "skip"
        );
        
        CloseEachLoopsUntil(loop);
        Chunk.CodeGenerator.Emit(OpCode.JUMP, loop.StartLabel);
    }
}