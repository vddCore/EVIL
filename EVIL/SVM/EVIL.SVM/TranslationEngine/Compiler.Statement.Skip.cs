namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(SkipStatement skipStatement)
    {
        Chunk.CodeGenerator.Emit(OpCode.JUMP, Loop.StartLabel);
        _isUnreachable = true;
    }
}