namespace EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;

using EVIL.SVM.ExecutionEngine.Concurrency;

public delegate void ChunkInvokeHandler(Fiber fiber, Chunk chunk, bool isTailCall);