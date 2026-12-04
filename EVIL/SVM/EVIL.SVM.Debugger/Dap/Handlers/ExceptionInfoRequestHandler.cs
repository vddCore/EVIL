namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("exceptionInfo")]
internal sealed class ExceptionInfoRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var threadId = DapServerContext.GetArgumentInt(request.Arguments, "threadId", -1);

        if (context.Inspection.ExceptionByThreadId.TryGetValue(threadId, out var exceptionContext))
        {
            context.SendSuccessResponse(request, new
            {
                exceptionId = exceptionContext.Details.TypeName,
                description = exceptionContext.Details.Message,
                breakMode = "unhandled",
                details = exceptionContext.Details
            });
        }
        else
        {
            context.SendErrorResponse(
                request.Seq,
                request.Command,
                "No unhandled exception is available for this thread."
            );
        }

        return Task.CompletedTask;
    }
}