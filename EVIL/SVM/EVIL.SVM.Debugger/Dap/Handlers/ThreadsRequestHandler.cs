namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Collections.Generic;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("threads")]
internal sealed class ThreadsRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var threads = new List<object>();

        if (context.Session is { } session)
        {
            var fibers = session.GetFibers();
            for (var i = 0; i < fibers.Count; i++)
            {
                threads.Add(new
                {
                    id = fibers[i].GetHashCode(),
                    name = fibers[i] == context.Vm?.MainFiber
                        ? "MainFiber"
                        : $"Fiber #{i}"
                });
            }
        }

        context.SendSuccessResponse(request, new { threads });
        return Task.CompletedTask;
    }
}