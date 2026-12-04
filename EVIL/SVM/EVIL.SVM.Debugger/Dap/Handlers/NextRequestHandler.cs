namespace EVIL.SVM.Debugger.Dap.Handlers;

using System;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("next")]
internal sealed class NextRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        context.InvalidateInspectionState();
        var granularity = request.Arguments?.TryGetProperty("granularity", out var granularityProperty) == true
            ? granularityProperty.GetString()
            : null;

        if (string.Equals(granularity, "instruction", StringComparison.OrdinalIgnoreCase))
        {
            context.Session?.StepInstruction();
        }
        else
        {
            context.Session?.StepOver();
        }

        context.SendSuccessResponse(request);
        return Task.CompletedTask;
    }
}