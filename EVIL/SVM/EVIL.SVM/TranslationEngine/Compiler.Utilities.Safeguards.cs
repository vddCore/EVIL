namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Diagnostics;

public partial class Compiler
{
    private void ThrowIfVarReadOnly(string identifier)
    {
        if (!CurrentScope.IsSymbolWriteable(identifier, out var result))
        {
            var sym = result!.Value.Symbol;
                
            Log.TerminateWithFatal(
                CompilerDiagnostics.AttemptToWriteReadOnly.Create(
                    GetLocation(CurrentLocation),
                    [new RelatedLocation(sym.Location, "Defined here as read-only")],
                    sym.Type.ToString().ToLowerInvariant(),
                    sym.Name,
                    sym.Location.Line
                )
            );
        }
    }
}