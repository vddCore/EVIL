namespace EVIL.SVM.Debugger.Dap.Handlers;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;
using EVIL.SVM.ExecutionEngine.Diagnostics;

[DapRequestHandler("stackTrace")]
internal sealed class StackTraceRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var stackFrames = new List<object>();
        var threadId = DapServerContext.GetArgumentInt(request.Arguments, "threadId", -1);
        context.Inspection.ExceptionByThreadId.TryGetValue(threadId, out var exceptionContext);
        var hasExceptionContext = exceptionContext != null;
        var frames = exceptionContext?.StackFrames
                  ?? context.Session?.ActiveFiber?
                         .CallStack
                         .ToArray(skipNativeFrames: true)
                         .OfType<ScriptStackFrame>()
                         .ToArray() ?? [];

        foreach (var frame in frames)
        {
            var frameId = context.Inspection.RegisterFrame(frame);
            var chunkId = context.Chunks.GetOrRegisterChunk(
                frame.Chunk,
                context.RootChunk
            );
            
            var ip = (int)(hasExceptionContext ? frame.PreviousOpCodeIP : frame.IP);
            
            var instructionPointerReference = chunkId == 0
                ? $"0x{ip:X4}"
                : $"0x{((ulong)(uint)chunkId << 32) | (uint)ip:X8}";
            
            var location = context.Session != null && !hasExceptionContext
                ? context.Session.GetLocationForFrame(frame, ip)
                : frame.Chunk.DebugDatabase.GetLocationForIP(ip);
            
            var sourcePath = string.IsNullOrEmpty(location.FilePath)
                ? frame.Chunk.DebugDatabase.DefinedAt.FilePath ?? string.Empty
                : location.FilePath;
            
            var sourceName = sourcePath.StartsWith("builtin::", StringComparison.OrdinalIgnoreCase)
                ? Path.GetFileName(sourcePath["builtin::".Length..])
                : Path.GetFileName(sourcePath);

            object source = context.Sources.TryGetBuiltInSourceReference(sourcePath) is { } sourceReference
                ? new { name = sourceName, sourceReference }
                : new { name = sourceName, path = sourcePath };

            stackFrames.Add(new
            {
                id = frameId,
                name = frame.Chunk.Name ?? "<anonymous>",
                source,
                line = location.Line > 0 ? location.Line : 1,
                column = location.Column > 0 ? location.Column : 1,
                instructionPointerReference
            });
        }

        context.SendSuccessResponse(request, new
        {
            stackFrames,
            totalFrames = stackFrames.Count
        });
        return Task.CompletedTask;
    }
}