namespace EVIL.SVM.TranslationEngine.Optimization;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;

public sealed class BytecodeOptimizationContext
{
    private readonly List<InstructionRewriteRecord> _rewrites = [];

    public Chunk Chunk { get; }
    public ChunkDisassembly Disassembly { get; }
    public BytecodeControlFlowGraph ControlFlow { get; }
    
    public IReadOnlyList<Instruction> Instructions => Disassembly.Instructions;
    public bool HasChanges => _rewrites.Count > 0;

    internal BytecodeOptimizationContext(Chunk chunk)
    {
        Chunk = chunk ?? throw new ArgumentNullException(
            nameof(chunk)
        );
        
        Disassembly = InstructionDecoder.Decode(chunk);
        
        ControlFlow = new BytecodeControlFlowGraph(
            chunk,
            Disassembly
        );
    }

    public void RemoveInstructions(int startIndex, int instructionCount)
        => ReplaceInstructions(startIndex, instructionCount, ReadOnlyMemory<byte>.Empty);

    public void ReplaceInstructions(
        int startIndex,
        int instructionCount,
        ReadOnlyMemory<byte> replacementCode)
    {
        if (startIndex < 0 || instructionCount <= 0 || startIndex > Instructions.Count - instructionCount)
        {
            throw new ArgumentOutOfRangeException(nameof(startIndex));
        }

        var endIndex = startIndex + instructionCount;
        if (_rewrites.Any(rewrite =>
                startIndex < rewrite.StartIndex + rewrite.Count
                && rewrite.StartIndex < endIndex))
        {
            throw new InvalidOperationException("Bytecode rewrite ranges cannot overlap.");
        }

        var code = replacementCode.ToArray();
        var replacement = InstructionDecoder.Decode(Chunk, code);
        if (replacement.Instructions.Any(instruction => instruction.Mnemonic.StartsWith(
                "INVALID",
                StringComparison.Ordinal
            )))
        {
            throw new ArgumentException("Replacement code contains an invalid instruction.", nameof(replacementCode));
        }

        _rewrites.Add(new InstructionRewriteRecord(startIndex, instructionCount, code));
        _rewrites.Sort((left, right) => left.StartIndex.CompareTo(right.StartIndex));
    }

    internal void ApplyChanges()
    {
        if (!HasChanges)
        {
            return;
        }

        var output = new List<(byte[] Bytes, List<int> SourceOffsets)>();
        var rewriteIndex = 0;
        
        for (var instructionIndex = 0; instructionIndex < Instructions.Count;)
        {
            if (rewriteIndex < _rewrites.Count && _rewrites[rewriteIndex].StartIndex == instructionIndex)
            {
                var rewrite = _rewrites[rewriteIndex++];
                
                var sourceOffsets = Enumerable.Range(instructionIndex, rewrite.Count)
                    .Select(index => Instructions[index].Offset)
                    .ToList();
                
                var replacementInstructions = InstructionDecoder.Decode(Chunk, rewrite.Code).Instructions;

                for (var i = 0; i < replacementInstructions.Count; i++)
                {
                    output.Add((
                        replacementInstructions[i].RawBytes.ToArray(),
                        i == 0 ? sourceOffsets : []
                    ));
                }

                instructionIndex += rewrite.Count;
                continue;
            }

            var instruction = Instructions[instructionIndex++];
            output.Add((
                instruction.RawBytes.ToArray(),
                [instruction.Offset]
            ));
        }

        using var outputStream = new MemoryStream();
        var outputOffsets = new int[output.Count];
        var offsetMap = new Dictionary<int, int>();
        var debugOffsetMap = new Dictionary<int, int>();
        
        for (var i = 0; i < output.Count; i++)
        {
            outputOffsets[i] = (int)outputStream.Position;
            foreach (var sourceOffset in output[i].SourceOffsets)
            {
                offsetMap[sourceOffset] = outputOffsets[i];
                debugOffsetMap[sourceOffset] = outputOffsets[i];
            }

            outputStream.Write(output[i].Bytes);
        }

        var outputCode = outputStream.ToArray();
        offsetMap[Chunk.CanonicalCode.Length] = outputCode.Length;

        foreach (var instruction in Instructions)
        {
            if (offsetMap.ContainsKey(instruction.Offset))
            {
                continue;
            }

            var nextOutputIndex = output.FindIndex(entry => entry.SourceOffsets.Any(
                sourceOffset => sourceOffset > instruction.Offset
            ));
            offsetMap[instruction.Offset] = nextOutputIndex < 0
                ? outputCode.Length
                : outputOffsets[nextOutputIndex];
        }

        Chunk.RewriteCode(outputCode, offsetMap, debugOffsetMap);
    }
}