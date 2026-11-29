namespace EVIL.SVM.ExecutionEngine.Marshaling;

using EVIL.VM.VIK.TypeSystem;

public interface IDynamicValueProvider
{
    DynamicValue ToDynamicValue();
}