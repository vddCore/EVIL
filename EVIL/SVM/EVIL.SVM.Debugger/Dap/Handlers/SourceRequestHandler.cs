namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("source")]
internal sealed class SourceRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var sourceReference = DapServerContext.GetArgumentInt(request.Arguments, "sourceReference", 0);

        if (context.Sources.TryGetSourceContent(sourceReference, out var content))
        {
            context.SendSuccessResponse(request, new { content });
        }
        else
        {
            context.SendErrorResponse(
                request.Seq,
                request.Command,
                $"Source reference '{sourceReference}' is not available."
            );
        }

        return Task.CompletedTask;
    }
}