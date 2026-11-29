namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using System;
using System.Collections.Generic;
using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.TypeSystem;
using EVIL.VM.VIK.TypeSystem;

internal sealed class ConstantFoldingOptimizer : IBytecodeOptimizer
{
    private readonly record struct ConstantValue(DynamicValue Value, int StartIndex, int EndIndex);
    private readonly record struct FoldCandidate(int StartIndex, int EndIndex, DynamicValue Value);

    public void Optimize(BytecodeOptimizationContext context)
    {
        var candidates = new List<FoldCandidate>();
        var stack = new List<ConstantValue?>();
        var instructions = context.Instructions;

        for (var i = 0; i < instructions.Count; i++)
        {
            var instruction = instructions[i];
            
            if (BytecodeConstantUtilities.TryReadConstant(context.Chunk, instruction, out var constant))
            {
                stack.Add(new ConstantValue(constant, i, i + 1));
                continue;
            }

            if (IsUnaryOperation(instruction.OpCode))
            {
                var operand = Pop(stack);
                
                if (operand.HasValue
                    && BytecodeConstantUtilities.IsPrimitive(operand.Value.Value)
                    && TryEvaluateUnary(instruction.OpCode, operand.Value.Value, out var result))
                {
                    var folded = new ConstantValue(
                        result,
                        operand.Value.StartIndex,
                        i + 1
                    );
                    
                    stack.Add(folded);
                    
                    candidates.Add(
                        new FoldCandidate(
                            folded.StartIndex,
                            folded.EndIndex,
                            result
                        )
                    );
                }
                else
                {
                    stack.Add(null);
                }

                continue;
            }

            if (IsBinaryOperation(instruction.OpCode))
            {
                var right = Pop(stack);
                var left = Pop(stack);
                
                if (left.HasValue
                    && right.HasValue
                    && BytecodeConstantUtilities.IsPrimitive(left.Value.Value)
                    && BytecodeConstantUtilities.IsPrimitive(right.Value.Value)
                    && TryEvaluateBinary(
                        instruction.OpCode,
                        left.Value.Value,
                        right.Value.Value,
                        out var result
                    ))
                {
                    var folded = new ConstantValue(
                        result,
                        left.Value.StartIndex,
                        i + 1
                    );
                    
                    stack.Add(folded);
                    candidates.Add(
                        new FoldCandidate(
                            folded.StartIndex,
                            folded.EndIndex,
                            result
                        )
                    );
                }
                else
                {
                    stack.Add(null);
                }

                continue;
            }

            stack.Clear();
        }

        var selectedCandidates = candidates
            .Where(candidate => !candidates.Any(
                other => other.StartIndex <= candidate.StartIndex
                      && other.EndIndex >= candidate.EndIndex
                      && other != candidate)
            ).Where(candidate => !instructions
                .Skip(candidate.StartIndex)
                .Take(candidate.EndIndex - candidate.StartIndex)
                .Any(instruction => instruction.IsJumpTarget)
            ).OrderBy(candidate => candidate.StartIndex)
             .ToArray();

        foreach (var candidate in selectedCandidates)
        {
            context.ReplaceInstructions(
                candidate.StartIndex,
                candidate.EndIndex - candidate.StartIndex,
                BytecodeInstructionEncoder.EncodeConstant(
                    context.Chunk,
                    candidate.Value
                )
            );
        }
    }

    private static ConstantValue? Pop(List<ConstantValue?> stack)
    {
        if (stack.Count == 0)
        {
            return null;
        }

        var value = stack[^1];
        stack.RemoveAt(stack.Count - 1);
        return value;
    }

    private static bool IsUnaryOperation(OpCode opCode)
        => opCode is OpCode.ANEG
            or OpCode.BNOT
            or OpCode.LNOT
            or OpCode.LENGTH
            or OpCode.TOSTRING
            or OpCode.TONUMBER
            or OpCode.TYPE
            or OpCode.INC
            or OpCode.DEC;

    private static bool IsBinaryOperation(OpCode opCode)
        => opCode is OpCode.ADD
            or OpCode.SUB
            or OpCode.MUL
            or OpCode.DIV
            or OpCode.MOD
            or OpCode.SHL
            or OpCode.SHR
            or OpCode.BAND
            or OpCode.BOR
            or OpCode.BXOR
            or OpCode.LAND
            or OpCode.LOR
            or OpCode.CEQ
            or OpCode.CNE
            or OpCode.CGT
            or OpCode.CGE
            or OpCode.CLT
            or OpCode.CLE
            or OpCode.DEQ
            or OpCode.DNE;

    private static bool TryEvaluateUnary(OpCode opCode, DynamicValue value, out DynamicValue result)
    {
        try
        {
            result = opCode switch
            {
                OpCode.ANEG => value.ArithmeticallyNegate(),
                OpCode.BNOT => value.BitwiseNegate(),
                OpCode.LNOT => value.LogicallyNegate(),
                OpCode.LENGTH => value.GetLength(),
                OpCode.TOSTRING => value.ConvertToString(),
                OpCode.TONUMBER => value.ConvertToNumber(),
                OpCode.TYPE => value.Type,
                OpCode.INC => value.Increment(),
                OpCode.DEC => value.Decrement(),
                _ => DynamicValue.Nil
            };

            return true;
        }
        catch (Exception)
        {
            result = DynamicValue.Nil;
            return false;
        }
    }

    private static bool TryEvaluateBinary(
        OpCode opCode,
        DynamicValue left,
        DynamicValue right,
        out DynamicValue result)
    {
        try
        {
            result = opCode switch
            {
                OpCode.ADD => left.Add(right),
                OpCode.SUB => left.Subtract(right),
                OpCode.MUL => left.Multiply(right),
                OpCode.DIV => left.DivideBy(right),
                OpCode.MOD => left.Modulo(right),
                OpCode.SHL => left.ShiftLeft(right),
                OpCode.SHR => left.ShiftRight(right),
                OpCode.BAND => left.BitwiseAnd(right),
                OpCode.BOR => left.BitwiseOr(right),
                OpCode.BXOR => left.BitwiseXor(right),
                OpCode.LAND => left.LogicalAnd(right),
                OpCode.LOR => left.LogicalOr(right),
                OpCode.CEQ => left.IsEqualTo(right),
                OpCode.CNE => left.IsNotEqualTo(right),
                OpCode.CGT => left.IsGreaterThan(right),
                OpCode.CGE => left.IsGreaterThanOrEqualTo(right),
                OpCode.CLT => left.IsLessThan(right),
                OpCode.CLE => left.IsLessThanOrEqualTo(right),
                OpCode.DEQ => left.IsDeeplyEqualTo(right),
                OpCode.DNE => left.IsDeeplyNotEqualTo(right),
                _ => DynamicValue.Nil
            };

            return true;
        }
        catch (Exception)
        {
            result = DynamicValue.Nil;
            return false;
        }
    }
}