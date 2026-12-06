namespace EVIL.SVM.ExecutionEngine.Fusion.Rules;

using EVIL.SVM.ExecutionEngine.Fusion;

internal sealed class GetClosureLoadOneFusionRule : ReadAndLoadOneFusionRule
{
    protected override FusedReadSource ReadSource => FusedReadSource.Closure;
}