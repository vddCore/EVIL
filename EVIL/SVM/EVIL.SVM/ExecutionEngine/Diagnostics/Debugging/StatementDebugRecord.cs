namespace EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;

using EVIL.Core.Diagnostics;

public sealed record StatementDebugRecord(
    int IP,
    SourceLocation Location,
    bool IsStepBoundary = true
);
