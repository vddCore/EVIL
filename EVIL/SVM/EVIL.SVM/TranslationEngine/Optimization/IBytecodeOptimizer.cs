namespace EVIL.SVM.TranslationEngine.Optimization;

public interface IBytecodeOptimizer
{
    void Optimize(BytecodeOptimizationContext context);
}