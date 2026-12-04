namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("stepOut")]
internal sealed class StepOutRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        context.InvalidateInspectionState();
        context.Session?.StepOut();
        context.SendSuccessResponse(request);
        return Task.CompletedTask;
    }
}