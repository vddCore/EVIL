namespace EVIL.SVM.ExecutionEngine.Fusion.Rules;

using EVIL.SVM.ExecutionEngine.Fusion;

internal sealed class GetLocalLoadOneFusionRule : ReadAndLoadOneFusionRule
{
    protected override FusedReadSource ReadSource => FusedReadSource.Local;
}