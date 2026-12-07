namespace EVIL.SVM.TranslationEngine.Optimization.Optimizers;

using System.Collections.Generic;

internal static class DefaultBytecodeOptimizers
{
    public static IEnumerable<IBytecodeOptimizer> Create()
    {
        yield return new ConstantFoldingOptimizer();
        yield return new ShortCircuitConstantOptimizer();
        yield return new ConstantFoldingOptimizer();
        yield return new ConstantBranchOptimizer();
        yield return new SafeNavigationChainOptimizer();
        yield return new PeepholeOptimizer();
        yield return new BranchThreadingOptimizer();
        yield return new ConditionalJumpFoldingOptimizer();
        yield return new NegatedBranchOptimizer();
        yield return new RepeatedLocalReadOptimizer();
        yield return new RedundantStackOptimizer();
        yield return new ReachabilityOptimizer();
    }
}