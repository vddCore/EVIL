namespace EVIL.SVM.TranslationEngine.Scoping;

using EVIL.Core.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics;

internal record Symbol(
    string Name, 
    int Id, 
    Symbol.SymbolType Type,
    bool ReadWrite,
    SourceLocation Location,
    ClosureInfo? ClosureInfo)
{
    public string TypeName => Type
        .ToString()
        .ToLowerInvariant();
        
    public enum SymbolType
    {
        Local,
        Parameter,
        Closure,
        Global
    }
}