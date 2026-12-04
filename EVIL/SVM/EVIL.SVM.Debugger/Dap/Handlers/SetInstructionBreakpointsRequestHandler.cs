namespace EVIL.SVM.Debugger.Dap.Handlers;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("setInstructionBreakpoints")]
internal sealed class SetInstructionBreakpointsRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var args = request.Arguments;
        var breakpoints = new List<object>();

        if (context.Session != null && args.HasValue && args.Value.TryGetProperty("breakpoints", out var requestedBreakpoints))
        {
            foreach (var breakpoint in requestedBreakpoints.EnumerateArray())
            {
                var instructionReference = breakpoint.GetProperty("instructionReference").GetString() ?? "";
                var offset = breakpoint.TryGetProperty("offset", out var offsetProperty)
                    ? offsetProperty.GetInt32()
                    : 0;
                var condition = breakpoint.TryGetProperty("condition", out var conditionProperty)
                    ? conditionProperty.GetString()
                    : null;
                var hitCondition = breakpoint.TryGetProperty("hitCondition", out var hitConditionProperty)
                    ? hitConditionProperty.GetString()
                    : null;

                if (context.Chunks.TryResolveMemoryLocation(
                        instructionReference,
                        context.RootChunk,
                        context.Session,
                        out var targetChunk,
                        out var baseOffset,
                        out var chunkId)
                    && targetChunk != null)
                {
                    var targetIp = Math.Max(0, baseOffset + offset);
                    var breakpointId = context.Session.AddAddressBreakpoint(
                        targetChunk,
                        targetIp,
                        condition,
                        hitCondition
                    );
                    var resolvedReference = chunkId == 0
                        ? $"0x{targetIp:X4}"
                        : $"0x{((ulong)(uint)chunkId << 32) | (uint)targetIp:X8}";

                    breakpoints.Add(new
                    {
                        id = breakpointId,
                        verified = true,
                        instructionReference = resolvedReference,
                        offset = 0
                    });
                }
                else
                {
                    breakpoints.Add(new
                    {
                        id = 0,
                        verified = false,
                        instructionReference,
                        message = "Unable to resolve instruction reference address"
                    });
                }
            }
        }

        context.SendSuccessResponse(request, new { breakpoints });
        return Task.CompletedTask;
    }
}