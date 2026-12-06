namespace EVIL.SVM.ExecutionEngine.Fusion;

using System.Collections.Generic;

internal interface IExecutionPlanFusionRule
{
    bool TryFuse(
        IReadOnlyList<DecodedExecutionOperation> operations,
        int index,
        ExecutionPlanFusionContext context,
        out DecodedExecutionOperation fusedOperation
    );
}