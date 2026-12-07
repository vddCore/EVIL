namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(BreakStatement breakStatement)
    {
        var loop = ResolveLoop(
            breakStatement.Label,
            breakStatement,
            "break"
        );
        
        CloseEachLoopsUntil(loop);
        Chunk.CodeGenerator.Emit(OpCode.JUMP, loop.EndLabel);
    }
}