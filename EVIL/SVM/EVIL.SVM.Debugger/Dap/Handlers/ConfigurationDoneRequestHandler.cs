namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("configurationDone")]
internal sealed class ConfigurationDoneRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        context.SendSuccessResponse(request);
        context.ConfigurationDone?.TrySetResult(true);
        return Task.CompletedTask;
    }
}