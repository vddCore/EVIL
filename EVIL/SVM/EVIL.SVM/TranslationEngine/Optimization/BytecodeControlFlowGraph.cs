namespace EVIL.SVM.TranslationEngine.Optimization;

using System;
using System.Collections.Generic;
using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;

public sealed class BytecodeControlFlowGraph
{
    public IReadOnlyList<IReadOnlyList<int>> Successors { get; }
    public IReadOnlyList<IReadOnlyList<int>> Predecessors { get; }

    internal BytecodeControlFlowGraph(Chunk chunk, ChunkDisassembly disassembly)
    {
        var instructions = disassembly.Instructions;
        var codeLength = chunk.CanonicalCode.Length;

        var indexByOffset = instructions
            .Select((instruction, index) => (instruction.Offset, index))
            .ToDictionary(item => item.Offset, item => item.index);

        var successors = Enumerable.Range(0, instructions.Count)
            .Select(_ => new HashSet<int>())
            .ToArray();


        for (var index = 0; index < instructions.Count; index++)
        {
            var instruction = instructions[index];
            foreach (var region in chunk.ProtectedRegions)
            {
                if (instruction.Offset >= region.BodyStartAddress
                    && instruction.Offset < region.BodyEndAddress)
                {
                    AddTarget(
                        indexByOffset,
                        successors,
                        codeLength,
                        index,
                        region.HandlerAddress
                    );
                }
            }

            switch (instruction.OpCode)
            {
                case OpCode.JUMP:
                {
                    AddTarget(
                        indexByOffset,
                        successors,
                        codeLength,
                        index,
                        instruction.TargetOffset
                    );

                    break;
                }

                case OpCode.FJMP:
                case OpCode.TJMP:
                case OpCode.NJMP:
                case OpCode.VJMP:
                {
                    AddTarget(
                        indexByOffset,
                        successors,
                        codeLength,
                        index,
                        instruction.TargetOffset
                    );

                    AddTarget(
                        indexByOffset,
                        successors,
                        codeLength,
                        index,
                        index + 1 < instructions.Count
                            ? instructions[index + 1].Offset
                            : codeLength
                    );

                    break;
                }

                case OpCode.SWITCH:
                {
                    foreach (var branchTarget in instruction.BranchTargets)
                    {
                        AddTarget(
                            indexByOffset,
                            successors,
                            codeLength,
                            index,
                            branchTarget.TargetOffset
                        );
                    }

                    break;
                }

                case OpCode.RETRY:
                {
                    var regionId = (int)instruction.Operands[0].RawValue;
                    if ((uint)regionId < (uint)chunk.ProtectedRegions.Count)
                    {
                        AddTarget(
                            indexByOffset,
                            successors,
                            codeLength,
                            index,
                            chunk.ProtectedRegions[regionId].BodyStartAddress
                        );
                    }

                    break;
                }

                case OpCode.RET:
                case OpCode.THROW:
                case OpCode.TAILINVOKE:
                    break;

                default:
                {
                    AddTarget(
                        indexByOffset,
                        successors,
                        codeLength,
                        index, 
                        index + 1 < instructions.Count
                            ? instructions[index + 1].Offset
                            : codeLength
                    );

                    break;
                }
            }
        }

        var predecessors = Enumerable.Range(0, instructions.Count)
            .Select(_ => new HashSet<int>())
            .ToArray();

        for (var sourceIndex = 0; sourceIndex < successors.Length; sourceIndex++)
        {
            foreach (var targetIndex in successors[sourceIndex])
            {
                predecessors[targetIndex].Add(sourceIndex);
            }
        }

        Successors = Array.AsReadOnly(
            successors.Select(targets => (IReadOnlyList<int>)Array.AsReadOnly(
                    targets.OrderBy(index => index
                    ).ToArray()
                )
            ).ToArray()
        );

        Predecessors = Array.AsReadOnly(
            predecessors.Select(sources => (IReadOnlyList<int>)Array.AsReadOnly(
                    sources.OrderBy(index => index
                    ).ToArray()
                )
            ).ToArray()
        );
    }

    private void AddTarget(
        Dictionary<int, int> indexByOffset,
        HashSet<int>[] successors,
        int codeLength,
        int sourceIndex,
        int? targetOffset)
    {
        if (targetOffset is { } target
            && target != codeLength
            && indexByOffset.TryGetValue(target, out var targetIndex))
        {
            successors[sourceIndex].Add(targetIndex);
        }
    }
}