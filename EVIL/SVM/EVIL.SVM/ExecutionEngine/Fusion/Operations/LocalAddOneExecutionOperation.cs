namespace EVIL.SVM.ExecutionEngine.Fusion.Operations;

using EVIL.SVM.ExecutionEngine.Diagnostics;

internal sealed class LocalAddOneExecutionOperation : DecodedExecutionOperation
{
    internal int LocalIndex { get; }

    internal LocalAddOneExecutionOperation(
        DecodedExecutionInstruction[] sourceInstructions,
        int localIndex
    ) : base(sourceInstructions)
    {
        LocalIndex = localIndex;
    }

    protected override DecodedExecutionOperation WithSourceInstructions(
        DecodedExecutionInstruction[] sourceInstructions
    )
        => new LocalAddOneExecutionOperation(sourceInstructions, LocalIndex);
}