namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Collections.Generic;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;

[DapRequestHandler("evil/disassembleProgram")]
internal sealed class ProgramDisassemblyRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        if (context.RootChunk == null)
        {
            context.SendErrorResponse(
                request.Seq,
                request.Command,
                "There is no active EVIL program to disassemble."
            );
            return Task.CompletedTask;
        }

        var instructions = new List<DisassembledInstructionDto>();
        
        AddChunkInstructions(
            context.RootChunk,
            context,
            instructions
        );
        
        context.SendSuccessResponse(
            request,
            new { instructions }
        );
        
        return Task.CompletedTask;
    }

    private static void AddChunkInstructions(
        Chunk chunk,
        DapServerContext context,
        ICollection<DisassembledInstructionDto> instructions)
    {
        var chunkId = context.Chunks.GetOrRegisterChunk(chunk, context.RootChunk);
        var disassembly = chunk.Disassemble();
        for (var index = 0; index < disassembly.Instructions.Count; index++)
        {
            var instruction = DisassembleRequestHandler.CreateInstructionDto(
                chunk,
                chunkId,
                disassembly.Instructions[index],
                resolveSymbols: true
            );
            
            if (index == 0 && chunkId > 0)
            {
                instruction.ChunkName = string.IsNullOrWhiteSpace(chunk.Name)
                    ? $"chunk-{chunkId}"
                    : chunk.Name;
            }

            instructions.Add(instruction);
        }

        for (var index = 0; index < chunk.SubChunkCount; index++)
        {
            AddChunkInstructions(
                chunk.SubChunks[index],
                context,
                instructions
            );
        }
    }
}