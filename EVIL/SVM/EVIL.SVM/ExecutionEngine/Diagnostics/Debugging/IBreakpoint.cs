namespace EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;

using EVIL.Core.Diagnostics;

public interface IBreakpoint
{
    int Id { get; }
    SourceLocation Location { get; }
    
    bool Enabled { get; set; }
    bool IsVerified { get; }
    
    string? Condition { get; }
    string? HitCondition { get; }
    
    int HitCount { get; }
    
    int BoundIP { get; }
    Chunk? BoundChunk { get; }
}
