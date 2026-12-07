namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(EachStatement eachStatement)
    {
        InNewLocalScopeDo(() =>
        {
            int keyLocal = Chunk.AllocateLocal();
            int valueLocal = -1;
            var isKeyValue = false;

            try
            {
                CurrentScope.DefineLocal(
                    eachStatement.KeyIdentifier.Name,
                    keyLocal,
                    false,
                    GetLocation(eachStatement.KeyIdentifier)
                );
                
                Chunk.DebugDatabase.SetLocalName(
                    keyLocal,
                    eachStatement.KeyIdentifier.Name,
                    false
                );
            }
            catch (DuplicateSymbolException dse)
            {
                Log.TerminateWithFatal(
                    CompilerDiagnostics.DuplicateSymbolInScope.Create(
                        GetLocation(eachStatement.KeyIdentifier),
                        [new RelatedLocation(dse.Location, "Previously defined here")],
                        eachStatement.KeyIdentifier.Name,
                        dse.ExistingSymbol.TypeName,
                        dse.Location.Line,
                        dse.Location.Column
                    ),
                    dse
                );

                // Return just in case - TerminateWithFatal should never return, ever.
                return;
            }

            if (eachStatement.ValueIdentifier != null)
            {
                valueLocal = Chunk.AllocateLocal();

                try
                {
                    CurrentScope.DefineLocal(
                        eachStatement.ValueIdentifier.Name,
                        valueLocal,
                        false,
                        GetLocation(eachStatement.ValueIdentifier)
                    );
                    
                    Chunk.DebugDatabase.SetLocalName(
                        valueLocal, 
                        eachStatement.ValueIdentifier.Name, 
                        false
                    );
                }
                catch (DuplicateSymbolException dse)
                {
                    Log.TerminateWithFatal(
                        CompilerDiagnostics.DuplicateSymbolInScope.Create(
                            GetLocation(eachStatement.ValueIdentifier),
                            [new RelatedLocation(dse.Location, "Previously defined here")],
                            eachStatement.ValueIdentifier.Name,
                            dse.ExistingSymbol.TypeName,
                            dse.Location.Line,
                            dse.Location.Column
                        ),
                        dse
                    );

                    // Return just in case - TerminateWithFatal should never return, ever.
                    return;
                }

                isKeyValue = true;
            }

            Visit(eachStatement.Iterable);
            Chunk.CodeGenerator.Emit(OpCode.EACH);
                
            InNewLoopDo(Loop.LoopKind.Each, eachStatement.Label?.Name, () =>
            {
                Chunk.UpdateLabel(Loop.StartLabel, Chunk.CodeGenerator.IP);
                Chunk.CodeGenerator.Emit(OpCode.NEXT, isKeyValue ? 1 : 0);
                Chunk.CodeGenerator.Emit(OpCode.FJMP, Loop.EndLabel);
                Chunk.CodeGenerator.Emit(OpCode.SETLOCAL, keyLocal);

                if (isKeyValue)
                {
                    Chunk.CodeGenerator.Emit(OpCode.SETLOCAL, valueLocal);
                }

                Visit(eachStatement.Statement);
                Chunk.CodeGenerator.Emit(OpCode.JUMP, Loop.StartLabel);
                
                Chunk.UpdateLabel(Loop.EndLabel, Chunk.CodeGenerator.IP);
                var previousLocation = CurrentLocation;
                try
                {
                    CurrentLocation = GetLocation(eachStatement);
                    Chunk.CodeGenerator.Emit(OpCode.EEND);
                }
                finally
                {
                    CurrentLocation = previousLocation;
                }
            }, false);
        });
    }
}