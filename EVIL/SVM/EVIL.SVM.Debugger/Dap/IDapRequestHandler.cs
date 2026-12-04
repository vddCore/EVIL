namespace EVIL.SVM.Debugger.Dap;

using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

internal interface IDapRequestHandler
{
    Task HandleAsync(DapRequest request, DapServerContext context);
}