namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Expressions;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(FnExpression fnExpression)
    {
        var id = InAnonymousSubChunkDo(() =>
        {
            InNewClosedScopeDo(() =>
            {
                Chunk.DebugDatabase.DefinedAt = GetLocation(fnExpression);

                if (fnExpression.ParameterList != null)
                {
                    Visit(fnExpression.ParameterList);
                }

                Visit(fnExpression.Statement);

                FinalizeChunk(
                    GetFunctionExitLocation(
                        fnExpression.Statement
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