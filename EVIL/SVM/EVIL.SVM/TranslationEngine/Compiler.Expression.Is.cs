namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Expressions;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(IsExpression isExpression)
    {
        Visit(isExpression.Target);

        if (isExpression.IsManagedTypeCheck)
        {
            Chunk.CodeGenerator.Emit(OpCode.NTYPE);

            if (isExpression.ManagedTypeName is not null)
            {
                Visit(isExpression.ManagedTypeName);
            }
            else
            {
                var name = isExpression.ExtensionTypeReference!.Name;
                
                var stringId = Chunk.StringPool.FetchOrAdd(
                    name
                );
                
                Chunk.CodeGenerator.Emit(
                    OpCode.LDSTR,
                    (int)stringId
                );
            }
        }
        else
        {
            Chunk.CodeGenerator.Emit(OpCode.TYPE);
            Chunk.CodeGenerator.Emit(
                OpCode.LDTYPE,
                (byte)isExpression.Type.Value
            );
        }
        
        Chunk.CodeGenerator.Emit(
            isExpression.Invert 
                ? OpCode.CNE 
                : OpCode.CEQ
        );
    }
}