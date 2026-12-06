namespace EVIL.VM.VIK.Scripting;

public readonly record struct ScriptModuleRequest(
    string Specifier,
    string RequestingTranslationUnit
);