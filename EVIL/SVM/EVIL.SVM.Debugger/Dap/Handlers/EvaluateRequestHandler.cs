namespace EVIL.SVM.Debugger.Dap.Handlers;

using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;

[DapRequestHandler("evaluate")]
internal sealed class EvaluateRequestHandler : IDapRequestHandler
{
    public Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var expression = request.Arguments?.GetProperty("expression").GetString() ?? "";
        var frameId = request.Arguments?.TryGetProperty("frameId", out var frameProperty) == true
            ? frameProperty.GetInt32()
            : 0;

        if (context.Session != null && context.Inspection.GetFrame(frameId) is { } frame)
        {
            var result = context.Session.EvaluateInFrame(frame, expression, out var evaluationException);

            if (evaluationException != null)
            {
                var details = DapExceptionInfoBuilder.CreateEvaluationDetails(evaluationException);
                context.SendSuccessResponse(request, new
                {
                    result = $"{details.TypeName}: {details.Message}",
                    type = details.TypeName,
                    variablesReference = context.Inspection.RegisterVariableReference(
                        VariableContainer.ForExceptionDetails(details)
                    )
                });
            }
            else
            {
                context.SendSuccessResponse(request, new
                {
                    result = context.Variables.FormatVariableValue(result),
                    type = result.Type.ToString(),
                    variablesReference = context.Variables.RegisterValueReference(result, frame)
                });
            }
        }
        else
        {
            context.SendSuccessResponse(request, new
            {
                result = "<no frame available>",
                variablesReference = 0
            });
        }

        return Task.CompletedTask;
    }
}