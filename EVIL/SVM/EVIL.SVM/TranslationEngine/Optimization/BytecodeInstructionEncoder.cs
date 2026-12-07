namespace EVIL.SVM.TranslationEngine.Optimization;

using System;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.VM.VIK.TypeSystem;

internal static class BytecodeInstructionEncoder
{
    public static byte[] EncodeConstant(Chunk chunk, DynamicValue value)
    {
        using var temporaryChunk = new Chunk(
            chunk.Name,
            [],
            chunk.StringPool
        );
        
        switch (value.Type)
        {
            case DynamicValueType.Nil:
            {
                temporaryChunk.CodeGenerator.Emit(
                    OpCode.LDNIL
                );
                
                break;
            }
            
            case DynamicValueType.Number:
            {
                temporaryChunk.CodeGenerator.EmitNumber(
                    value.Number
                );
                
                break;
            }
            
            case DynamicValueType.Boolean:
            {
                temporaryChunk.CodeGenerator.Emit(
                    value.Boolean
                        ? OpCode.LDTRUE
                        : OpCode.LDFALSE
                );
                
                break;
            }

            case DynamicValueType.String:
            {
                temporaryChunk.CodeGenerator.Emit(
                    OpCode.LDSTR,
                    checked((int)chunk.StringPool.FetchOrAdd(value.String!))
                );
                
                break;
            }

            case DynamicValueType.TypeCode:
            {
                temporaryChunk.CodeGenerator.Emit(
                    OpCode.LDTYPE,
                    (byte)value.TypeCode
                );
                
                break;
            }

            default:
            {
                throw new ArgumentException(
                    $"Cannot encode constant type '{value.Type}'.",
                    nameof(value)
                );
            }
        }

        return temporaryChunk.Code;
    }

    public static byte[] EncodeJump(Chunk chunk, int targetOffset)
        => EncodeJump(chunk, OpCode.JUMP, targetOffset);

    public static byte[] EncodeJump(Chunk chunk, OpCode opCode, int targetOffset)
    {
        using var temporaryChunk = new Chunk(
            chunk.Name,
            [], 
            chunk.StringPool
        );
        
        temporaryChunk.CodeGenerator.Emit(
            opCode
        );
        
        temporaryChunk.CodeGenerator.Emit(
            targetOffset
        );
        
        return temporaryChunk.Code;
    }
}