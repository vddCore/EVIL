namespace EVIL.SVM.ExecutionEngine.Fusion;

using System.Collections.Generic;
using EVIL.SVM.ExecutionEngine.Fusion.Rules;

internal static class ExecutionPlanFusionPipeline
{
    private static readonly IExecutionPlanFusionRule[] Rules =
    [
        new EachHeaderFusionRule(),
        new LocalIncrementFusionRule(),
        new LessThanBranchFusionRule(),
        new LocalAddOneFusionRule(),
        new GetLocalLoadOneFusionRule(),
        new GetArgumentLoadOneFusionRule(),
        new GetClosureLoadOneFusionRule()
    ];

    internal static DecodedExecutionOperation[] Apply(
        IReadOnlyList<DecodedExecutionOperation> operations,
        ExecutionPlanFusionContext context
    )
    {
        var fused = new List<DecodedExecutionOperation>(operations.Count);

        for (var index = 0; index < operations.Count;)
        {
            var matched = false;

            foreach (var rule in Rules)
            {
                if (!rule.TryFuse(operations, index, context, out var fusedOperation))
                {
                    continue;
                }

                fused.Add(fusedOperation);
                index += fusedOperation.SourceInstructionCount;
                
                matched = true;
                break;
            }

            if (!matched)
            {
                fused.Add(operations[index]);
                index++;
            }
        }

        return [..fused];
    }
}