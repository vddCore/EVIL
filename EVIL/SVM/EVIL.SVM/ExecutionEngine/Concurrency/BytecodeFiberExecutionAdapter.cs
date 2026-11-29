namespace EVIL.SVM.ExecutionEngine.Concurrency;

using System;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.Concurrency;

internal sealed class BytecodeFiberExecutionAdapter : IFiberExecutionAdapter<Fiber>
{
    private readonly Fiber _fiber;
    private readonly ExecutionUnit _executionUnit;

    public BytecodeFiberExecutionAdapter(
        VirtualMachineBase virtualMachine,
        Fiber fiber,
        ValueStack evaluationStack,
        CallStack callStack)
    {
        _fiber = fiber;
        
        _executionUnit = new ExecutionUnit(
            virtualMachine.Global,
            fiber,
            evaluationStack,
            callStack
        );
    }

    public void Execute(Fiber fiber, ushort instructionBudget)
    {
        if (!ReferenceEquals(fiber, _fiber))
        {
            throw new InvalidOperationException("The bytecode adapter can execute only its owning fiber.");
        }

        _executionUnit.Step(instructionBudget);
    }
}