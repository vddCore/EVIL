namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("setVariable")]
internal sealed class SetVariableRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var name = request.Arguments?.GetProperty("name").GetString() ?? "";
        var value = request.Arguments?.GetProperty("value").GetString() ?? "";
        var variableReference = request.Arguments?.GetProperty("variablesReference").GetInt32() ?? 0;
        context.Variables.SetVariable(context, request, variableReference, name, value);
        return Task.CompletedTask;
    }
}