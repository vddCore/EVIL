namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(TryStatement tryStatement)
    {
        var statementEndLabel = Chunk.CreateLabel();
        var regionId = Chunk.ProtectedRegions.Count;
        var region = Chunk.AllocateProtectedRegion();
        region.HandlerExceptionTypeIdentifier = tryStatement.HandlerExceptionTypeIdentifier?.Name;

        Chunk.CodeGenerator.Emit(OpCode.ENTER, regionId);

        _blockProtectors.Push((Chunk, regionId));
        try
        {
            region.BodyStartAddress = Chunk.CodeGenerator.IP;
            Visit(tryStatement.InnerStatement);
            region.BodyEndAddress = Chunk.CodeGenerator.IP;
            
            Chunk.CodeGenerator.Emit(OpCode.LEAVE, regionId);
            Chunk.CodeGenerator.Emit(OpCode.JUMP, statementEndLabel);
            
            region.HandlerAddress = Chunk.CodeGenerator.IP;

            if (tryStatement.HandlerStatement != null)
            {
                InNewLocalScopeDo(() =>
                {
                    Chunk.CodeGenerator.Emit(OpCode.LEAVE_H, regionId);

                    if (tryStatement.HandlerExceptionLocal != null)
                    {
                        var exceptionLocalId = Chunk.AllocateLocal();
                        
                        CurrentScope.DefineLocal(
                            tryStatement.HandlerExceptionLocal.Name,
                            exceptionLocalId,
                            false,
                            GetLocation(tryStatement.HandlerExceptionLocal)
                        );
                        
                        Chunk.DebugDatabase.SetLocalName(
                            exceptionLocalId,
                            tryStatement.HandlerExceptionLocal.Name,
                            false
                        );

                        EmitVarSet(tryStatement.HandlerExceptionLocal.Name);
                    }
                    else
                    {
                        Chunk.CodeGenerator.Emit(OpCode.POP);
                    }

                    Visit(tryStatement.HandlerStatement);
                });
            }
            else
            {
                Chunk.CodeGenerator.Emit(OpCode.LEAVE_H, regionId);
                Chunk.CodeGenerator.Emit(OpCode.POP);
            }
        }
        finally
        {
            _blockProtectors.Pop();
        }
            
        Chunk.UpdateLabel(statementEndLabel, Chunk.CodeGenerator.IP);
    }
            
}