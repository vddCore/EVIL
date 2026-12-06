namespace EVIL.SVM.ExecutionEngine.Fusion.Operations;

using EVIL.SVM.ExecutionEngine.Diagnostics;

internal sealed class ReadAndLoadConstantExecutionOperation : DecodedExecutionOperation
{
    internal FusedReadSource ReadSource { get; }
    internal int ReadIndex { get; }
    internal OpCode ConstantOpCode { get; }

    internal ReadAndLoadConstantExecutionOperation(
        DecodedExecutionInstruction[] sourceInstructions,
        FusedReadSource readSource,
        int readIndex,
        OpCode constantOpCode
    ) : base(sourceInstructions)
    {
        ReadSource = readSource;
        ReadIndex = readIndex;
        ConstantOpCode = constantOpCode;
    }

    protected override DecodedExecutionOperation WithSourceInstructions(
        DecodedExecutionInstruction[] sourceInstructions
    )
        => new ReadAndLoadConstantExecutionOperation(
            sourceInstructions,
            ReadSource,
            ReadIndex,
            ConstantOpCode
        );
}