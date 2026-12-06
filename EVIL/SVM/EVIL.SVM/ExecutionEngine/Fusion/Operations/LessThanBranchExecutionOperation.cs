namespace EVIL.SVM.ExecutionEngine.Fusion.Operations;

using EVIL.SVM.ExecutionEngine.Diagnostics;

internal sealed class LessThanBranchExecutionOperation : DecodedExecutionOperation
{
    internal LessThanBranchExecutionOperation(
        DecodedExecutionInstruction[] sourceInstructions
    ) : base(sourceInstructions)
    {
    }

    protected override DecodedExecutionOperation WithSourceInstructions(
        DecodedExecutionInstruction[] sourceInstructions
    )
        => new LessThanBranchExecutionOperation(sourceInstructions);
}