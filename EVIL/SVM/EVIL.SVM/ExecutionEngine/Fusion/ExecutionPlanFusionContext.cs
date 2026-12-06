namespace EVIL.SVM.ExecutionEngine.Fusion;

using System.Collections.Generic;

internal sealed class ExecutionPlanFusionContext
{
    internal IReadOnlySet<int> BranchTargetOffsets { get; }
    internal IReadOnlySet<int> ProtectedRegionBoundaries { get; }

    internal ExecutionPlanFusionContext(
        IReadOnlySet<int> branchTargetOffsets,
        IReadOnlySet<int> protectedRegionBoundaries)
    {
        BranchTargetOffsets = branchTargetOffsets;
        ProtectedRegionBoundaries = protectedRegionBoundaries;
    }
}