namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(FnStatement fnStatement)
    {
        var localId = -1;
        if (fnStatement.IsLocalDefinition)
        {
            localId = Chunk.AllocateLocal();

            try
            {
                CurrentScope.DefineLocal(
                    fnStatement.Identifier.Name,
                    localId,
                    false,
                    GetLocation(fnStatement.Identifier)
                );
            }
            catch (DuplicateSymbolException dse)
            {
                Log.TerminateWithFatal(
                    CompilerDiagnostics.DuplicateSymbolInScope.Create(
                        GetLocation(fnStatement.Identifier),
                        [new RelatedLocation(dse.Location, "Previously defined here")],
                        fnStatement.Identifier.Name,
                        dse.ExistingSymbol.TypeName,
                        dse.Location.Line,
                        dse.Location.Column
                    ),
                    dse
                );

                // Return just in case - TerminateWithFatal should never return, ever.
                return;
            }

            Chunk.DebugDatabase.SetLocalName(
                localId,
                fnStatement.Identifier.Name,
                false
            );
        }

        var id = InNamedSubChunkDo(fnStatement.Identifier.Name, () =>
        {
            InNewClosedScopeDo(() =>
            {
                Chunk.DebugDatabase.DefinedAt = GetLocation(fnStatement);

                InNewLocalScopeDo(() =>
                {
                    if (fnStatement.ParameterList != null)
                    {
                        Visit(fnStatement.ParameterList);
                    }

                    Visit(fnStatement.Statement);
                });

                FinalizeChunk(
                    GetFunctionExitLocation(
                        fnStatement.Statement
                    )
                );
                    
                if (fnStatement.AttributeList != null)
                {
                    Visit(fnStatement.AttributeList);
                }
            });
        }, out var wasExistingReplaced, out var replacedChunk);

        if (wasExistingReplaced)
        {
            Log.Report(
                CompilerDiagnostics.FnStatementRedefinedExistingChunk.Create(
                    GetLocation(fnStatement),
                    [new RelatedLocation(replacedChunk.DebugDatabase.DefinedAt, "Previously defined here")],
                    replacedChunk.Name,
                    fnStatement.Location.Line,
                    replacedChunk.DebugDatabase.DefinedAt.FilePath ?? string.Empty,
                    replacedChunk.DebugDatabase.DefinedAt.Line
                )
            );
        }

        Chunk.CodeGenerator.Emit(OpCode.LDCNK, id);
            
        if (fnStatement.IsLocalDefinition)
        {
            Chunk.CodeGenerator.Emit(OpCode.SETLOCAL, localId);
        }
        else
        {
            Chunk.CodeGenerator.Emit(
                OpCode.LDSTR,
                (int)Chunk.StringPool.FetchOrAdd(fnStatement.Identifier.Name)
            );
            Chunk.CodeGenerator.Emit(OpCode.SETGLOBAL);
        }
    }
}