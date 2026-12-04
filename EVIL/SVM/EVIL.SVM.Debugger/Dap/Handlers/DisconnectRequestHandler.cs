namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("disconnect")]
internal sealed class DisconnectRequestHandler : IDapRequestHandler
{
    public async Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var canceledBeforeConfiguration = context.ConfigurationDone?.TrySetResult(false) == true;
        context.InvalidateInspectionState();
        context.Session?.Detach();
        context.Vm?.Stop();
        context.RestoreConsoleOutput();
        context.IsRunning = false;

        context.SendSuccessResponse(request);

        if (canceledBeforeConfiguration && context.ExecutionTask != null)
        {
            await context.ExecutionTask;
        }
    }
}