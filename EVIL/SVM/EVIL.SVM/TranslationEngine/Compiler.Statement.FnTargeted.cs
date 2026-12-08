namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(FnTargetedStatement fnTargetedStatement)
    {
        string primaryName;
            
        switch (fnTargetedStatement.PrimaryTarget)
        {
            case SelfExpression:
            {
                primaryName = "self";
                break;
            }

            case IdentifierNode identifierNode:
            {
                primaryName = identifierNode.Name;
                break;
            }

            default:
            {
                Log.TerminateWithFatal(
                    CompilerDiagnostics.UnexpectedSyntaxNode.Create(
                        GetLocation(fnTargetedStatement.PrimaryTarget),
                        fnTargetedStatement.PrimaryTarget.GetType().Name
                    )
                );

                return;
            }
        }
            
        var targetedChunkName = $"{primaryName}::{fnTargetedStatement.SecondaryIdentifier.Name}";
            
        var id = InNamedSubChunkDo(
            targetedChunkName,
            () =>
            {
                InNewClosedScopeDo(() =>
                {
                    Chunk.DebugDatabase.DefinedAt = GetLocation(fnTargetedStatement);
                    Chunk.MarkSelfAware();
                    Chunk.AllocateParameter(); /* implicit `self' */ 

                    if (fnTargetedStatement.ParameterList != null)
                    {
                        Visit(fnTargetedStatement.ParameterList);
                    }

                    Visit(fnTargetedStatement.InnerStatement);
                    FinalizeChunk(
                        GetFunctionExitLocation(
                            fnTargetedStatement.InnerStatement
                        )
                    );

                    if (fnTargetedStatement.AttributeList != null)
                    {
                        Visit(fnTargetedStatement.AttributeList);
                    }
                });
            }, out var wasExistingReplaced, 
               out var replacedChunk,
               allocateNewVersionOnRedefinition: true
        );
            
        if (wasExistingReplaced)
        {
            Log.Report(
                CompilerDiagnostics.FnTargetedStatementRedefinedExistingChunk.Create(
                    GetLocation(fnTargetedStatement),
                    [new RelatedLocation(
                        replacedChunk.DebugDatabase.DefinedAt,
                        "Previously defined here"
                    )],
                    replacedChunk.Name,
                    fnTargetedStatement.Location.Line,
                    replacedChunk.DebugDatabase.DefinedAt.FilePath ?? string.Empty,
                    replacedChunk.DebugDatabase.DefinedAt.Line
                )
            );
        }
            
        Chunk.CodeGenerator.Emit(
            OpCode.LDCNK,
            id
        );

        if (fnTargetedStatement.IsSelfTargeting)
        {
            Visit(fnTargetedStatement.PrimaryTarget);
        }
        else
        {
            EmitVarGet(primaryName);
        }
            
        var identifierNameId = (int)Chunk.StringPool.FetchOrAdd(
            fnTargetedStatement.SecondaryIdentifier.Name
        );
        
        Chunk.CodeGenerator.EmitSetProp(identifierNameId);
    }
}