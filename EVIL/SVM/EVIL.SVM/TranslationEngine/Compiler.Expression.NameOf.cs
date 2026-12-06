namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Expressions;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(NameOfExpression nameOfExpression)
    {
        var stringId = Chunk.StringPool.FetchOrAdd(nameOfExpression.Name);
        Chunk.CodeGenerator.Emit(
            OpCode.LDSTR,
            (int)stringId
        );
    }
}