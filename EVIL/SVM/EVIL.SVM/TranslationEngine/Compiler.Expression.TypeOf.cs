namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(TypeOfExpression typeOfExpression)
    {
        if (!typeOfExpression.IsNative
            && typeOfExpression.Target is ExtensionTypeNode extensionTypeReference)
        {
            var stringId = Chunk.StringPool.FetchOrAdd(
                extensionTypeReference.Name
            );
            
            Chunk.CodeGenerator.Emit(
                OpCode.LDSTR,
                (int)stringId
            );
            
            return;
        }

        Visit(typeOfExpression.Target);

        if (typeOfExpression.IsNative)
        {
            var nonNativeObjectLabel = Chunk.CreateLabel();
            var endLabel = Chunk.CreateLabel();

            Chunk.CodeGenerator.Emit(OpCode.DUP);
            Chunk.CodeGenerator.Emit(OpCode.TYPE);
            Chunk.CodeGenerator.Emit(OpCode.LDTYPE, (byte)DynamicValueTypeCode.NativeObject);
            Chunk.CodeGenerator.Emit(OpCode.CEQ);
            Chunk.CodeGenerator.Emit(OpCode.FJMP, nonNativeObjectLabel);
            Chunk.CodeGenerator.Emit(OpCode.NTYPE);

            Chunk.CodeGenerator.Emit(OpCode.JUMP, endLabel);

            Chunk.UpdateLabel(nonNativeObjectLabel, Chunk.CodeGenerator.IP);
            Chunk.CodeGenerator.Emit(OpCode.POP);
            Chunk.CodeGenerator.Emit(OpCode.LDNIL);

            Chunk.UpdateLabel(endLabel, Chunk.CodeGenerator.IP);
        }
        else
        {
            Chunk.CodeGenerator.Emit(OpCode.TYPE);
        }
    }
}