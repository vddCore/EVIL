namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("pause")]
internal sealed class PauseRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        context.Session?.Pause();
        context.SendSuccessResponse(request);
        return Task.CompletedTask;
    }
}