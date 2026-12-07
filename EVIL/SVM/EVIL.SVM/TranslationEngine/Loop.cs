namespace EVIL.SVM.TranslationEngine;

using EVIL.SVM.ExecutionEngine.Diagnostics;

internal class Loop
{
    public enum LoopKind
    {
        For,
        While,
        DoWhile,
        Each
    }
        
    public Chunk Chunk { get; }
    public LoopKind Kind { get; }
    public string? Name { get; }

    public int StartLabel { get; }
    public int EndLabel { get; }
    public int ExtraLabel { get; }

    internal Loop(Chunk chunk, LoopKind kind, bool needsExtraLabel, string? name)
    {
        Chunk = chunk;
        Kind = kind;
        Name = name;
            
        StartLabel = Chunk.CreateLabel();
        EndLabel = Chunk.CreateLabel();

        if (needsExtraLabel)
        {
            ExtraLabel = Chunk.CreateLabel();
        }
    }
}