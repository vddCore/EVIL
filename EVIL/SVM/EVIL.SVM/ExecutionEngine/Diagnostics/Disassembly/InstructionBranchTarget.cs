namespace EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;

public readonly record struct InstructionBranchTarget(int OperandOffset, int TargetOffset);