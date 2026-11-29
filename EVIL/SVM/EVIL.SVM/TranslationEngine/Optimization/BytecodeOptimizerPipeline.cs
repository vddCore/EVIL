namespace EVIL.SVM.TranslationEngine.Optimization;

using System;
using System.Collections.Generic;
using System.Linq;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public sealed class BytecodeOptimizerPipeline
{
    private readonly IBytecodeOptimizer[] _optimizers;

    public BytecodeOptimizerPipeline(IEnumerable<IBytecodeOptimizer> optimizers)
    {
        ArgumentNullException.ThrowIfNull(optimizers);
        _optimizers = optimizers.Select(
            optimizer => optimizer ?? throw new ArgumentException(
                "Optimizer collection cannot contain null entries.",
                nameof(optimizers)
        )).ToArray();
    }

    public void Optimize(Chunk rootChunk)
    {
        ArgumentNullException.ThrowIfNull(rootChunk);
        
        OptimizeChunk(rootChunk);
    }

    private void OptimizeChunk(Chunk chunk)
    {
        foreach (var optimizer in _optimizers)
        {
            var context = new BytecodeOptimizationContext(chunk);
            
            optimizer.Optimize(context);
            context.ApplyChanges();
        }

        foreach (var subChunk in chunk.SubChunks.ToArray())
        {
            OptimizeChunk(subChunk);
        }
    }
}