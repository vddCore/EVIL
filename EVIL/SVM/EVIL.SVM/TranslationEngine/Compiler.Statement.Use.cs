namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(UseStatement useStatement)
    {
        var symbol = useStatement.Alias == null
            ? null
            : RegisterValSymbol(useStatement.Alias, false);

        CurrentLocation = GetLocation(useStatement);
        Chunk.MarkThrowing();

        Chunk.CodeGenerator.Emit(
            OpCode.LDSTR,
            (int)Chunk.StringPool.FetchOrAdd(useStatement.Specifier)
        );
        
        Chunk.CodeGenerator.Emit(
            OpCode.LDSTR,
            (int)Chunk.StringPool.FetchOrAdd(CurrentFileName)
        );
        
        Chunk.CodeGenerator.Emit(OpCode.IMPORT);

        if (symbol == null)
        {
            Chunk.CodeGenerator.Emit(OpCode.POP);
        }
        else
        {
            EmitValBindingSet(symbol);
        }
    }
}