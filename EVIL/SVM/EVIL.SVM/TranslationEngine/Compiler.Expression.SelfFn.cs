namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Expressions;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(SelfFnExpression selfFnExpression)
    {
        var id = InAnonymousSubChunkDo(() =>
        {
            InNewClosedScopeDo(() =>
            {
                Chunk.DebugDatabase.DefinedAt = GetLocation(selfFnExpression);

                Chunk.MarkSelfAware();
                /* implicit `self' */ Chunk.AllocateParameter();

                if (selfFnExpression.ParameterList != null)
                {
                    Visit(selfFnExpression.ParameterList);
                }

                Visit(selfFnExpression.Statement);
                    
                FinalizeChunk(
                    GetFunctionExitLocation(
                        selfFnExpression.Statement
                    )
                );
            });
        });

        Chunk.CodeGenerator.Emit(
            OpCode.LDCNK,
            id
        );
    }
}