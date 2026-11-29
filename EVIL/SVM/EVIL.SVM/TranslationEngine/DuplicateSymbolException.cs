namespace EVIL.SVM.TranslationEngine;

using System;
using EVIL.SVM.TranslationEngine.Scoping;

public class DuplicateSymbolException : Exception
{
    internal Symbol ExistingSymbol { get; }

    public string SymbolName => ExistingSymbol.Name;
    public int Line => ExistingSymbol.DefinedOnLine;
    public int Column => ExistingSymbol.DefinedOnColumn;

    internal DuplicateSymbolException(Symbol existingSymbol, string message) 
        : base(message)
    {
        ExistingSymbol = existingSymbol;
    }
}