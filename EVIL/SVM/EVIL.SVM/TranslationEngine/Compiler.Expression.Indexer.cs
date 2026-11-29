namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(IndexerExpression indexerExpression)
    {
        if (indexerExpression.IsConditional)
        {
            var endIndexerLabel = Chunk.CreateLabel();
            var indexLabel = Chunk.CreateLabel();
            Visit(indexerExpression.Indexable);

            Chunk.CodeGenerator.Emit(OpCode.DUP);
            Chunk.CodeGenerator.Emit(OpCode.VJMP, indexLabel);
            Chunk.CodeGenerator.Emit(OpCode.JUMP, endIndexerLabel);
            Chunk.UpdateLabel(indexLabel, Chunk.CodeGenerator.IP);

            EmitIndexerLookup(indexerExpression);
            Chunk.UpdateLabel(endIndexerLabel, Chunk.CodeGenerator.IP);
        }
        else
        {
            Visit(indexerExpression.Indexable);
            EmitIndexerLookup(indexerExpression);
        }
    }

    private void EmitIndexerLookup(IndexerExpression indexerExpression)
    {
        if (indexerExpression.IsRange || indexerExpression.IsFromEndIndex)
        {
            var flags = (SliceFlags)0;

            if (indexerExpression.StartExpression != null)
            {
                Visit(indexerExpression.StartExpression);
                
                flags |= SliceFlags.StartPresent;

                if (indexerExpression.StartIsFromEnd 
                    || indexerExpression.IsFromEndIndex)
                {
                    flags |= SliceFlags.StartFromEnd;
                }
            }

            if (indexerExpression.EndExpression != null)
            {
                Visit(indexerExpression.EndExpression);
                
                flags |= SliceFlags.EndPresent;

                if (indexerExpression.EndIsFromEnd)
                {
                    flags |= SliceFlags.EndFromEnd;
                }
            }

            if (indexerExpression.IsFromEndIndex)
            {
                flags |= SliceFlags.ScalarResult;
            }

            Chunk.CodeGenerator.Emit(OpCode.SLICE, (byte)flags);
            return;
        }

        if (!indexerExpression.CreateTableIfNonExistent
            && indexerExpression.KeyExpression is StringConstant { IsInterpolated: false } sc)
        {
            var strId = (int)Chunk.StringPool.FetchOrAdd(sc.Value);
            Chunk.CodeGenerator.EmitGetProp(strId);
        }
        else
        {
            Visit(indexerExpression.KeyExpression!);
            Chunk.CodeGenerator.Emit(
                indexerExpression.CreateTableIfNonExistent
                    ? OpCode.INOCT
                    : OpCode.INDEX
            );
        }
    }
}