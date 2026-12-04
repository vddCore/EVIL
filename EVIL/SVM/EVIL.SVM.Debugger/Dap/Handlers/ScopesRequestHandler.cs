namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Collections.Generic;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("scopes")]
internal sealed class ScopesRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var frameId = request.Arguments?.GetProperty("frameId").GetInt32() ?? 0;
        var scopes = new List<object>();
        var session = context.Session;

        if (context.Inspection.GetFrame(frameId) is { } frame && session != null)
        {
            var upvalues = session.GetFrameUpvalues(frame);
            var localsReference = context.Inspection.RegisterScopeReference(
                frame,
                DapScopeReferenceKind.Locals,
                VariableContainer.ForScope(
                    () => [..session.GetFrameLocals(frame)],
                    (name, value) => session.TrySetFrameLocal(frame, name, value),
                    frame
                )
            );
            var argumentsReference = context.Inspection.RegisterScopeReference(
                frame,
                DapScopeReferenceKind.Arguments,
                VariableContainer.ForScope(
                    () => [..session.GetFrameArguments(frame)],
                    (name, value) => session.TrySetFrameArgument(frame, name, value),
                    frame
                )
            );

            scopes.Add(new
            {
                name = "Locals",
                variablesReference = localsReference,
                expensive = false
            });
            scopes.Add(new
            {
                name = "Arguments",
                variablesReference = argumentsReference,
                expensive = false
            });

            if (upvalues.Count > 0)
            {
                var upvaluesReference = context.Inspection.RegisterScopeReference(
                    frame,
                    DapScopeReferenceKind.Upvalues,
                    VariableContainer.ForScope(
                        () => context.Variables.GetFrameUpvalueVariables(frame, upvalues),
                        (name, value) => context.Variables.TrySetFrameUpvalue(frame, upvalues, name, value),
                        frame
                    )
                );
                scopes.Add(new
                {
                    name = "Upvalues",
                    variablesReference = upvaluesReference,
                    expensive = false
                });
            }

            var globals = session.VirtualMachine.Global;
            var globalsReference = context.Inspection.RegisterScopeReference(
                frame,
                DapScopeReferenceKind.Globals,
                VariableContainer.ForScope(
                    () => context.Variables.GetGlobalVariables(globals),
                    (name, value) => context.Variables.TrySetGlobalVariable(globals, name, value),
                    frame
                )
            );
            scopes.Add(new
            {
                name = "Globals",
                presentationHint = "globals",
                variablesReference = globalsReference,
                expensive = true
            });
        }

        context.SendSuccessResponse(request, new { scopes });
        return Task.CompletedTask;
    }
}