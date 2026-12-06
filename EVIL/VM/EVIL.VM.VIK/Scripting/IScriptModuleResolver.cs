namespace EVIL.VM.VIK.Scripting;

using EVIL.VM.VIK.TypeSystem;

public interface IScriptModuleResolver
{
    DynamicValue Resolve(ScriptModuleRequest request);
}