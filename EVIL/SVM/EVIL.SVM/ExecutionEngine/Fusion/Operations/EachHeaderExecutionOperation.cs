namespace EVIL.SVM.ExecutionEngine.Fusion.Operations;

using EVIL.SVM.ExecutionEngine.Diagnostics;

internal sealed class EachHeaderExecutionOperation : DecodedExecutionOperation
{
    internal int FirstLocalIndex { get; }
    internal int? SecondLocalIndex { get; }

    internal EachHeaderExecutionOperation(
        DecodedExecutionInstruction[] sourceInstructions,
        int firstLocalIndex,
        int? secondLocalIndex
    ) : base(sourceInstructions)
    {
        FirstLocalIndex = firstLocalIndex;
        SecondLocalIndex = secondLocalIndex;
    }

    protected override DecodedExecutionOperation WithSourceInstructions(
        DecodedExecutionInstruction[] sourceInstructions
    )
        => new EachHeaderExecutionOperation(
            sourceInstructions,
            FirstLocalIndex,
            SecondLocalIndex
        );
}