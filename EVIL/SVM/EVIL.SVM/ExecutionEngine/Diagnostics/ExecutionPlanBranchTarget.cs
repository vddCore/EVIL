namespace EVIL.SVM.ExecutionEngine.Diagnostics;

internal readonly record struct ExecutionPlanBranchTarget(
    int ByteOffset,
    int OperationIndex
);