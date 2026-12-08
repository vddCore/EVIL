namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("initialize")]
internal sealed class InitializeRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        context.SendSuccessResponse(request, new
        {
            supportsConfigurationDoneRequest = true,
            supportsConditionalBreakpoints = true,
            supportsHitConditionalBreakpoints = true,
            supportsEvaluateForHovers = true,
            supportsSetVariable = true,
            supportsDisassembleRequest = false,
            supportsInstructionBreakpoints = true,
            supportsSteppingGranularity = true,
            supportsExceptionInfoRequest = true
        });
        return Task.CompletedTask;
    }
}