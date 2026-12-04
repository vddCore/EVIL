namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EVIL.Core.Diagnostics;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("setBreakpoints")]
internal sealed class SetBreakpointsRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var args = request.Arguments;
        var sourcePath = args?.GetProperty("source")
                              .GetProperty("path")
                              .GetString() ?? string.Empty;
        var breakpoints = new List<object>();

        if (context.Session is { } session)
        {
            session.BreakpointManager.ClearBreakpoints(sourcePath);

            if (args?.TryGetProperty("breakpoints", out var requestedBreakpoints) == true)
            {
                foreach (var breakpoint in requestedBreakpoints.EnumerateArray())
                {
                    var line = breakpoint.GetProperty("line").GetInt32();
                    var column = breakpoint.TryGetProperty("column", out var columnProperty)
                        ? columnProperty.GetInt32()
                        : 0;
                    var condition = breakpoint.TryGetProperty("condition", out var conditionProperty)
                        ? conditionProperty.GetString()
                        : null;
                    var hitCondition = breakpoint.TryGetProperty("hitCondition", out var hitConditionProperty)
                        ? hitConditionProperty.GetString()
                        : null;

                    var breakpointId = session.AddBreakpoint(
                        new SourceLocation(sourcePath, line, column),
                        condition,
                        hitCondition
                    );
                    var match = session.GetBreakpoints().FirstOrDefault(candidate => candidate.Id == breakpointId);

                    breakpoints.Add(new
                    {
                        id = breakpointId,
                        verified = match?.IsVerified ?? false,
                        line = match?.Location.Line ?? line
                    });
                }
            }
        }

        context.SendSuccessResponse(request, new { breakpoints });
        return Task.CompletedTask;
    }
}