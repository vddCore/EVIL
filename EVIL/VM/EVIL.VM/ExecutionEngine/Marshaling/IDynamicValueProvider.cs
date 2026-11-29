namespace EVIL.VM.ExecutionEngine.Marshaling;

using EVIL.VM.ExecutionEngine.TypeSystem;
using EVIL.VM.VIK.TypeSystem;

public interface IDynamicValueProvider
{
    DynamicValue ToDynamicValue();
}