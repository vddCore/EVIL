namespace EVIL.Core.Grammar;

using System;
using EVIL.Core.Diagnostics;

public class ParserException(
    string message,
    SourceLocation location,
    bool isIncomplete = false) : Exception(message)
{
    public SourceLocation Location { get; } = location;
    public bool IsIncomplete { get; } = isIncomplete;
}
