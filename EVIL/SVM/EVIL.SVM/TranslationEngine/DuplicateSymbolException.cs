namespace EVIL.SVM.TranslationEngine;

using System;
using EVIL.Core.Diagnostics;
using EVIL.SVM.TranslationEngine.Scoping;

public class DuplicateSymbolException : Exception
{
    internal Symbol ExistingSymbol { get; }

    public string SymbolName => ExistingSymbol.Name;
    public SourceLocation Location => ExistingSymbol.Location;

    internal DuplicateSymbolException(Symbol existingSymbol, string message) 
        : base(message)
    {
        ExistingSymbol = existingSymbol;
    }
}