namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using System.Collections.Generic;
using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;

internal sealed class ReachabilityOptimizer : IBytecodeOptimizer
{
    public void Optimize(BytecodeOptimizationContext context)
    {
        var instructions = context.Instructions;
        var codeLength = context.Chunk.CanonicalCode.Length;
        
        if (instructions.Count == 0
            || instructions.Any(instruction => instruction.Mnemonic.StartsWith(
                "INVALID",
                System.StringComparison.Ordinal
            )))
        {
            return;
        }

        var indexByOffset = instructions
            .Select((instruction, index) => (instruction.Offset, index))
            .ToDictionary(item => item.Offset, item => item.index);
        if (context.Chunk.ProtectedRegions.Any(region =>
                !IsCodeBoundary(region.BodyStartAddress, indexByOffset, codeLength)
                || !IsCodeBoundary(region.BodyEndAddress, indexByOffset, codeLength)
                || !IsCodeBoundary(region.HandlerAddress, indexByOffset, codeLength)
                || region.BodyStartAddress > region.BodyEndAddress))
        {
            return;
        }

        var reachable = new HashSet<int>();
        var pending = new Queue<int>();
        pending.Enqueue(0);

        while (pending.TryDequeue(out var index))
        {
            if (index >= instructions.Count || !reachable.Add(index))
            {
                continue;
            }

            var instruction = instructions[index];
            foreach (var region in context.Chunk.ProtectedRegions)
            {
                if (instruction.Offset >= region.BodyStartAddress
                    && instruction.Offset < region.BodyEndAddress
                    && !AddTarget(region.HandlerAddress, indexByOffset, codeLength, pending))
                {
                    return;
                }
            }

            switch (instruction.OpCode)
            {
                case OpCode.JUMP:
                {
                    if (!AddTarget(instruction.TargetOffset, indexByOffset, codeLength, pending))
                    {
                        return;
                    }

                    break;
                }

                case OpCode.FJMP:
                case OpCode.TJMP:
                case OpCode.NJMP:
                case OpCode.VJMP:
                {
                    if (!AddTarget(instruction.TargetOffset, indexByOffset, codeLength, pending))
                    {
                        return;
                    }

                    if (index + 1 < instructions.Count)
                    {
                        pending.Enqueue(index + 1);
                    }

                    break;
                }

                case OpCode.SWITCH:
                {
                    if (instruction.BranchTargets.Count == 0)
                    {
                        return;
                    }

                    foreach (var branchTarget in instruction.BranchTargets)
                    {
                        if (!AddTarget(branchTarget.TargetOffset, indexByOffset, codeLength, pending))
                        {
                            return;
                        }
                    }

                    break;
                }
                
                case OpCode.RETRY:
                {
                    var regionId = (int)instruction.Operands[0].RawValue;
                    if ((uint)regionId >= (uint)context.Chunk.ProtectedRegions.Count
                        || !AddTarget(
                            context.Chunk.ProtectedRegions[regionId].BodyStartAddress,
                            indexByOffset,
                            codeLength,
                            pending
                        ))
                    {
                        return;
                    }
                    break;
                }

                case OpCode.RET:
                case OpCode.THROW:
                case OpCode.TAILINVOKE:
                {
                    break;
                }

                default:
                {
                    if (index + 1 < instructions.Count)
                    {
                        pending.Enqueue(index + 1);
                    }

                    break;
                }
            }
        }

        for (var index = 0; index < instructions.Count;)
        {
            if (reachable.Contains(index))
            {
                index++;
                continue;
            }

            var startIndex = index;
            while (index < instructions.Count && !reachable.Contains(index))
            {
                index++;
            }

            context.RemoveInstructions(startIndex, index - startIndex);
        }
    }

    private static bool AddTarget(
        int? targetOffset,
        Dictionary<int, int> indexByOffset,
        int codeLength,
        Queue<int> pending)
    {
        if (targetOffset == codeLength)
        {
            return true;
        }

        if (targetOffset is not { } target || !indexByOffset.TryGetValue(target, out var index))
        {
            return false;
        }

        pending.Enqueue(index);
        return true;
    }

    private static bool IsCodeBoundary(
        int offset,
        Dictionary<int, int> indexByOffset,
        int codeLength)
        => offset == codeLength || indexByOffset.ContainsKey(offset);
}