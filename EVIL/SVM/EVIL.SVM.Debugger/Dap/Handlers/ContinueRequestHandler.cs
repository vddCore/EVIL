namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("continue")]
internal sealed class ContinueRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        context.InvalidateInspectionState();
        context.Session?.Continue();
        context.SendSuccessResponse(request, new { allThreadsContinued = true });
        return Task.CompletedTask;
    }
}