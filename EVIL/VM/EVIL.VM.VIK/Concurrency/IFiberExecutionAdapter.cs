namespace EVIL.VM.VIK.Concurrency;

public interface IFiberExecutionAdapter<in TFiber>
{
    void Execute(TFiber fiber, ushort instructionBudget);
}