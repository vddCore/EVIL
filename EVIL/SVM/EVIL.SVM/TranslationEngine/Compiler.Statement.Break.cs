namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(BreakStatement breakStatement)
    {
        Chunk.CodeGenerator.Emit(OpCode.JUMP, Loop.EndLabel);
        _isUnreachable = true;
    }
}