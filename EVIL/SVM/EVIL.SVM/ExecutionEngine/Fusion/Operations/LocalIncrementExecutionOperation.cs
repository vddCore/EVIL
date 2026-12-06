namespace EVIL.SVM.ExecutionEngine.Fusion.Operations;

using EVIL.SVM.ExecutionEngine.Diagnostics;

internal sealed class LocalIncrementExecutionOperation : DecodedExecutionOperation
{
    internal int LocalIndex { get; }

    internal LocalIncrementExecutionOperation(
        DecodedExecutionInstruction[] sourceInstructions,
        int localIndex
    ) : base(sourceInstructions)
    {
        LocalIndex = localIndex;
    }

    protected override DecodedExecutionOperation WithSourceInstructions(
        DecodedExecutionInstruction[] sourceInstructions
    )
        => new LocalIncrementExecutionOperation(sourceInstructions, LocalIndex);
}