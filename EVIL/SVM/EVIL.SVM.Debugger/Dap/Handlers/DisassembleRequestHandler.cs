namespace EVIL.SVM.Debugger.Dap.Handlers;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;

[DapRequestHandler("disassemble")]
internal sealed class DisassembleRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var args = request.Arguments;
        if (!args.HasValue)
        {
            context.SendErrorResponse(
                request.Seq,
                request.Command,
                "Arguments are required for disassemble."
            );
            return Task.CompletedTask;
        }

        var memoryReference = args.Value.TryGetProperty("memoryReference", out var memoryReferenceProperty)
            ? memoryReferenceProperty.GetString() ?? ""
            : "";
        var byteOffset = args.Value.TryGetProperty("offset", out var offsetProperty)
            ? offsetProperty.GetInt32()
            : 0;
        var instructionOffset = args.Value.TryGetProperty("instructionOffset", out var instructionOffsetProperty)
            ? instructionOffsetProperty.GetInt32()
            : 0;
        var instructionCount = args.Value.TryGetProperty("instructionCount", out var countProperty)
            ? countProperty.GetInt32()
            : 50;
        var resolveSymbols = !args.Value.TryGetProperty("resolveSymbols", out var resolveSymbolsProperty)
                           || resolveSymbolsProperty.GetBoolean();

        if (!context.Chunks.TryResolveMemoryLocation(
                memoryReference,
                context.RootChunk,
                context.Session,
                out var targetChunk,
                out var baseOffset,
                out var chunkId)
            || targetChunk == null)
        {
            context.SendErrorResponse(
                request.Seq,
                request.Command,
                $"Unable to resolve memory reference '{memoryReference}'."
            );
            return Task.CompletedTask;
        }

        var effectiveAddress = Math.Max(0, baseOffset + byteOffset);
        var disassembly = targetChunk.Disassemble();
        var instructions = disassembly.Instructions;
        var startIndex = disassembly.IndexOf(effectiveAddress);

        if (startIndex < 0)
        {
            for (var i = instructions.Count - 1; i >= 0; i--)
            {
                if (instructions[i].Offset <= effectiveAddress)
                {
                    startIndex = i;
                    break;
                }
            }

            if (startIndex < 0)
            {
                startIndex = 0;
            }
        }

        startIndex += instructionOffset;
        var clampedStart = Math.Max(0, startIndex);
        var takeCount = Math.Max(0, Math.Min(instructionCount, instructions.Count - clampedStart));
        var result = new List<DisassembledInstructionDto>(takeCount);

        for (var i = clampedStart; i < clampedStart + takeCount; i++)
        {
            result.Add(CreateInstructionDto(targetChunk, chunkId, instructions[i], resolveSymbols));
        }

        context.SendSuccessResponse(request, new { instructions = result });
        return Task.CompletedTask;
    }

    internal static DisassembledInstructionDto CreateInstructionDto(
        Chunk targetChunk,
        int chunkId,
        Instruction instruction,
        bool resolveSymbols)
    {
        var address = chunkId == 0
            ? $"0x{instruction.Offset:X4}"
            : $"0x{((ulong)(uint)chunkId << 32) | (uint)instruction.Offset:X8}";
        var instructionBytes = BitConverter.ToString(instruction.RawBytes.ToArray()).Replace("-", " ");
        var operands = instruction.Operands.Count > 0
            ? " " + string.Join(" ", instruction.Operands.Select(operand => operand.FormattedText))
            : string.Empty;
        var annotation = resolveSymbols && !string.IsNullOrEmpty(instruction.SymbolicAnnotation)
            ? $"  ; {instruction.SymbolicAnnotation}"
            : string.Empty;
        var instructionText = $"{instruction.Mnemonic}{operands}{annotation}";

        string? symbol = null;
        if (resolveSymbols)
        {
            if (instruction.Offset == 0 && !string.IsNullOrEmpty(targetChunk.Name))
            {
                symbol = targetChunk.Name;
            }
            else if (!string.IsNullOrEmpty(instruction.Label))
            {
                symbol = instruction.Label;
            }
        }

        SourceDto? location = null;
        int? line = null;
        int? column = null;
        int? endLine = null;
        int? endColumn = null;
        var sourceLocation = instruction.Location;

        if (instruction.Statement != null)
        {
            sourceLocation = instruction.Statement.Location;
            line = sourceLocation.Line;
            column = sourceLocation.Column;
            endLine = sourceLocation.EndLine;
            endColumn = sourceLocation.EndColumn;
        }
        else if (sourceLocation.Line > 0)
        {
            line = sourceLocation.Line;
            column = sourceLocation.Column > 0 ? sourceLocation.Column : 1;
            endLine = sourceLocation.EndLine > 0 ? sourceLocation.EndLine : sourceLocation.Line;
            endColumn = sourceLocation.EndColumn > 0 ? sourceLocation.EndColumn : column;
        }

        var sourceFile = string.IsNullOrEmpty(sourceLocation.FilePath)
            ? targetChunk.DebugDatabase.DefinedAt.FilePath ?? string.Empty
            : sourceLocation.FilePath;

        if (!string.IsNullOrEmpty(sourceFile) && line > 0)
        {
            location = new SourceDto
            {
                Name = Path.GetFileName(sourceFile),
                Path = sourceFile
            };
        }

        return new DisassembledInstructionDto
        {
            Address = address,
            InstructionBytes = instructionBytes,
            Instruction = instructionText,
            Symbol = symbol,
            Location = location,
            Line = line,
            Column = column,
            EndLine = endLine,
            EndColumn = endColumn
        };
    }
}