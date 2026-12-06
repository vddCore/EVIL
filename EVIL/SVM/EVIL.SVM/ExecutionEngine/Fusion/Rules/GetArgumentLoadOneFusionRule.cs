namespace EVIL.SVM.ExecutionEngine.Fusion.Rules;

using EVIL.SVM.ExecutionEngine.Fusion;

internal sealed class GetArgumentLoadOneFusionRule : ReadAndLoadOneFusionRule
{
    protected override FusedReadSource ReadSource => FusedReadSource.Argument;
}