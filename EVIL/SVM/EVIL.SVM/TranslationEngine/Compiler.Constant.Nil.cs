namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Constants;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(NilConstant nilConstant)
    {
        Chunk.CodeGenerator.Emit(OpCode.LDNIL);
    }
}