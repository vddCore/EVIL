namespace EVIL.Core.Lexical;

using System;
using EVIL.Core.Diagnostics;

public class LexerException(
    string message, 
    SourceLocation location) : Exception(message)
{
    public SourceLocation Location { get; } = location;
}
