namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.TranslationEngine.Scoping;
using Scope = EVIL.SVM.TranslationEngine.Scoping.Scope;

public partial class Compiler
{
    private void EmitConditionBranch(Expression condition, int trueLabel, int falseLabel, bool trueIsFallthrough)
    {
        if (condition is BinaryExpression { Type: BinaryOperationType.LogicalAnd } andBex)
        {
            var rhsLabel = Chunk.CreateLabel();
            EmitConditionBranch(andBex.Left, rhsLabel, falseLabel, true);
            
            Chunk.UpdateLabel(rhsLabel, Chunk.CodeGenerator.IP);
            EmitConditionBranch(andBex.Right, trueLabel, falseLabel, trueIsFallthrough);
        }
        else if (condition is BinaryExpression { Type: BinaryOperationType.LogicalOr } orBex)
        {
            var rhsLabel = Chunk.CreateLabel();
            EmitConditionBranch(orBex.Left, trueLabel, rhsLabel, false);
            
            Chunk.UpdateLabel(rhsLabel, Chunk.CodeGenerator.IP);
            EmitConditionBranch(orBex.Right, trueLabel, falseLabel, trueIsFallthrough);
        }
        else
        {
            Visit(condition);
            
            if (trueIsFallthrough)
            {
                Chunk.CodeGenerator.Emit(OpCode.FJMP, falseLabel);
            }
            else
            {
                Chunk.CodeGenerator.Emit(OpCode.TJMP, trueLabel);
            }
        }
    }

    private void FinalizeChunk(SourceLocation? functionExitLocation = null)
    {
        var returnsReplExpression = ReferenceEquals(
            Chunk,
            _rootChunk
        ) && _replExpressionStatement != null;

        for (var localId = 0; localId < Chunk.LocalCount; localId++)
        {
            if (!Chunk.DebugDatabase.TryGetLocalName(localId, out _))
            {
                Chunk.DebugDatabase.SetLocalHidden(localId);
            }
        }

        var wasSuppressingDebugRecords = _suppressDebugRecords;
        _suppressDebugRecords = true;

        try
        {
            var mapsExistingExit = false;
            if (functionExitLocation is { } existingExitLocation
                && Chunk.CodeGenerator.TryPeekOpCode(out var lastOpCode)
                && lastOpCode is OpCode.RET or OpCode.TAILINVOKE)
            {
                Chunk.DebugDatabase.AddSourceMapping(
                    existingExitLocation,
                    Chunk.CodeGenerator.IP - 1
                );

                mapsExistingExit = true;
            }

            if (!returnsReplExpression)
            {
                Chunk.CodeGenerator.Emit(OpCode.LDNIL);
            }

            if (functionExitLocation is { } fallbackExitLocation && !mapsExistingExit)
            {
                Chunk.DebugDatabase.AddSourceMapping(
                    fallbackExitLocation,
                    Chunk.CodeGenerator.IP
                );
            }

            Chunk.CodeGenerator.Emit(OpCode.RET);
        }
        finally
        {
            _suppressDebugRecords = wasSuppressingDebugRecords;
        }
        
        Chunk.BackpatchLabels();
    }
        
    private void EmitVarSet(string identifier)
    {
        var symbolInfo = FindSymbolInClosedScopes(identifier);

        if (symbolInfo != null)
        {
            var ownerScope = symbolInfo.Value.OwnerScope;
            var level = symbolInfo.Value.ClosedScopeLevel;
            var sym = symbolInfo.Value.Symbol;

            if (sym.Type == Symbol.SymbolType.Global)
            {
                EmitGlobalSet(identifier);
            }
            else if (level == 0)
            {
                switch (sym.Type)
                {
                    case Symbol.SymbolType.Local:
                    {
                        Chunk.CodeGenerator.Emit(
                            OpCode.SETLOCAL,
                            sym.Id
                        );
                        break;
                    }

                    case Symbol.SymbolType.Parameter:
                    {
                        Chunk.CodeGenerator.Emit(
                            OpCode.SETARG,
                            sym.Id
                        );
                        break;
                    }

                    case Symbol.SymbolType.Closure:
                    {
                        Chunk.CodeGenerator.Emit(
                            OpCode.SETCLOSURE,
                            sym.Id
                        );
                        break;
                    }
                }
            }
            else
            {
                ClosureType closureType;
                switch (sym.Type)
                {
                    case Symbol.SymbolType.Parameter:
                        closureType = ClosureType.Parameter;
                        break;
                    
                    case Symbol.SymbolType.Local:
                        closureType = ClosureType.Local;
                        break;
                    
                    case Symbol.SymbolType.Closure:
                        closureType = ClosureType.Closure;
                        break;

                    default:
                    {
                        Log.TerminateWithInternalFailure(
                            CompilerDiagnostics.InternalCompilerError.Create(
                                GetLocation(CurrentLocation),
                                $"Invalid type '{sym.Type}' for symbol '{identifier}'."
                            ),
                            dummyReturn: OpCode.NOOP
                        );
                        return;
                    }
                }

                var result = Chunk.AllocateClosure(
                    level,
                    sym.Id,
                    ownerScope.Chunk.Name,
                    closureType,
                    ReferenceEquals(ownerScope.Chunk, _rootChunk),
                    ownerScope.Chunk.ClosureOwnerId
                );

                try
                {
                    CurrentScope.DefineClosure(
                        sym.Name,
                        result.Id,
                        sym.ReadWrite,
                        sym.Location,
                        result.Closure
                    );
                }
                catch (DuplicateSymbolException dse)
                {
                    Log.TerminateWithFatal(
                        CompilerDiagnostics.DuplicateSymbolInScope.Create(
                            GetLocation(CurrentLocation),
                            [new RelatedLocation(dse.Location, "Previously defined here")],
                            sym.Name,
                            dse.ExistingSymbol.TypeName,
                            dse.Location.Line,
                            dse.Location.Column
                        ),
                        dse
                    );
                }

                Chunk.CodeGenerator.Emit(
                    OpCode.SETCLOSURE,
                    result.Id
                );
            }
        }
        else
        {
            EmitGlobalSet(identifier);
        }
    }

    private void EmitVarGet(string identifier)
    {
        var symbolInfo = FindSymbolInClosedScopes(identifier);

        if (symbolInfo != null)
        {
            var ownerScope = symbolInfo.Value.OwnerScope;
            var level = symbolInfo.Value.ClosedScopeLevel;
            var sym = symbolInfo.Value.Symbol;

            if (sym.Type == Symbol.SymbolType.Global)
            {
                EmitGlobalGet(identifier);
            }
            else if (level == 0)
            {
                switch (sym.Type)
                {
                    case Symbol.SymbolType.Local:
                    {
                        Chunk.CodeGenerator.Emit(
                            OpCode.GETLOCAL,
                            sym.Id
                        );
                        break;
                    }

                    case Symbol.SymbolType.Parameter:
                    {
                        Chunk.CodeGenerator.Emit(
                            OpCode.GETARG,
                            sym.Id
                        );
                        break;
                    }

                    case Symbol.SymbolType.Closure:
                    {
                        Chunk.CodeGenerator.Emit(
                            OpCode.GETCLOSURE,
                            sym.Id
                        );

                        break;
                    }
                }
            }
            else
            {
                ClosureType closureType;
                switch (sym.Type)
                {
                    case Symbol.SymbolType.Parameter:
                        closureType = ClosureType.Parameter;
                        break;
                    
                    case Symbol.SymbolType.Local:
                        closureType = ClosureType.Local;
                        break;
                    
                    case Symbol.SymbolType.Closure:
                        closureType = ClosureType.Closure;
                        break;

                    default:
                    {
                        Log.TerminateWithInternalFailure(
                            CompilerDiagnostics.InternalCompilerError.Create(
                                GetLocation(CurrentLocation),
                                $"Invalid type '{sym.Type}' for symbol '{identifier}'."
                            ),
                            dummyReturn: OpCode.NOOP
                        );
                        return;
                    }
                }
                
                var result = Chunk.AllocateClosure(
                    level,
                    sym.Id,
                    ownerScope.Chunk.Name,
                    closureType,
                    ReferenceEquals(ownerScope.Chunk, _rootChunk),
                    ownerScope.Chunk.ClosureOwnerId
                );

                try
                {
                    CurrentScope.DefineClosure(
                        sym.Name,
                        result.Id,
                        sym.ReadWrite,
                        sym.Location,
                        result.Closure
                    );
                }
                catch (DuplicateSymbolException dse)
                {
                    Log.TerminateWithFatal(
                        CompilerDiagnostics.DuplicateSymbolInScope.Create(
                            GetLocation(CurrentLocation),
                            [new RelatedLocation(dse.Location, "Previously defined here")],
                            sym.Name,
                            dse.ExistingSymbol.TypeName,
                            dse.Location.Line,
                            dse.Location.Column
                        ),
                        dse
                    );
                }

                Chunk.CodeGenerator.Emit(
                    OpCode.GETCLOSURE,
                    result.Id
                );
            }
        }
        else
        {
            EmitGlobalGet(identifier);
        }
    }

    private void EmitGlobalSet(string identifier)
    {
        Chunk.CodeGenerator.Emit(
            OpCode.LDSTR,
            (int)Chunk.StringPool.FetchOrAdd(identifier)
        );
        Chunk.CodeGenerator.Emit(OpCode.SETGLOBAL);
    }

    private void EmitGlobalGet(string identifier)
    {
        Chunk.CodeGenerator.Emit(
            OpCode.LDSTR,
            (int)Chunk.StringPool.FetchOrAdd(identifier)
        );
        Chunk.CodeGenerator.Emit(OpCode.GETGLOBAL);
    }

    private (int ClosedScopeLevel, Symbol Symbol, Scope OwnerScope)? FindSymbolInClosedScopes(string identifier)
    {
        for (var i = 0; i < _closedScopes.Count; i++)
        {
            var scope = _closedScopes[i];
            var result = scope.Find(identifier);

            if (result != null)
            {
                return (i, result.Value.Symbol, scope);
            }
        }

        return null;
    }
}