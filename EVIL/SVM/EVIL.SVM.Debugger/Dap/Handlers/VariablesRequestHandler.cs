namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Collections.Generic;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("variables")]
internal sealed class VariablesRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var variableReference = request.Arguments?.GetProperty("variablesReference").GetInt32() ?? 0;
        var start = DapServerContext.GetArgumentInt(request.Arguments, "start", 0);
        var count = DapServerContext.GetArgumentInt(request.Arguments, "count", int.MaxValue);
        var variables = new List<object>();

        if (context.Inspection.TryGetVariableReference(variableReference, out var container))
        {
            variables.AddRange(context.Variables.CreateVariables(container, start, count));
        }

        context.SendSuccessResponse(request, new { variables });
        return Task.CompletedTask;
    }
}