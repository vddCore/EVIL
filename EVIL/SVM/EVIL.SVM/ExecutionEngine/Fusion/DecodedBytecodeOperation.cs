namespace EVIL.SVM.ExecutionEngine.Fusion;

using EVIL.SVM.ExecutionEngine.Diagnostics;

internal sealed class DecodedBytecodeOperation : DecodedExecutionOperation
{
    internal DecodedBytecodeOperation(DecodedExecutionInstruction sourceInstruction)
        : base([sourceInstruction])
    {
    }

    protected override DecodedExecutionOperation WithSourceInstructions(
        DecodedExecutionInstruction[] sourceInstructions)
    {
        return new DecodedBytecodeOperation(sourceInstructions[0]);
    }
}