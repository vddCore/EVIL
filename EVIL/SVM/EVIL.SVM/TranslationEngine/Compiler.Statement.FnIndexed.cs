namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(FnIndexedStatement fnIndexedStatement)
    {
        var indexedChunkName = fnIndexedStatement.Indexer.BuildChainStringRepresentation();
            
        var id = InNamedSubChunkDo(
            indexedChunkName,
            () =>
            {
                InNewClosedScopeDo(() =>
                {
                    Chunk.DebugDatabase.DefinedAt = GetLocation(fnIndexedStatement);

                    if (fnIndexedStatement.ParameterList != null)
                    {
                        Visit(fnIndexedStatement.ParameterList);
                    }

                    Visit(fnIndexedStatement.InnerStatement);
                    FinalizeChunk(
                        GetFunctionExitLocation(
                            fnIndexedStatement.InnerStatement
                        )
                    );
                        
                    if (fnIndexedStatement.AttributeList != null)
                    {
                        Visit(fnIndexedStatement.AttributeList);
                    }
                });
            }, out var wasExistingReplaced, 
               out var replacedChunk,
               allocateNewVersionOnRedefinition: true
        );
            
        if (wasExistingReplaced)
        {
            Log.Report(
                CompilerDiagnostics.FnIndexedStatementRedefinedExistingChunk.Create(
                    GetLocation(fnIndexedStatement),
                    [new RelatedLocation(
                        replacedChunk.DebugDatabase.DefinedAt,
                        "Previously defined here"
                    )],
                    replacedChunk.Name,
                    fnIndexedStatement.Location.Line,
                    replacedChunk.DebugDatabase.DefinedAt.FilePath ?? string.Empty,
                    replacedChunk.DebugDatabase.DefinedAt.Line
                )
            );
        }
            
        Chunk.CodeGenerator.Emit(
            OpCode.LDCNK,
            id
        );

        Visit(fnIndexedStatement.Indexer.Indexable);

        if (!fnIndexedStatement.Indexer.CreateTableIfNonExistent
            && fnIndexedStatement.Indexer.KeyExpression is StringConstant { IsInterpolated: false } sc)
        {
            var strId = (int)Chunk.StringPool.FetchOrAdd(sc.Value);
            Chunk.CodeGenerator.EmitSetProp(strId);
        }
        else
        {
            Visit(fnIndexedStatement.Indexer.KeyExpression);
            Chunk.CodeGenerator.Emit(OpCode.ELSET);
        }
    }
}