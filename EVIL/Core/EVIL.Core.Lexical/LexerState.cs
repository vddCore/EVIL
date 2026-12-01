namespace EVIL.Core.Lexical;

using EVIL.Core.Diagnostics;

public record LexerState
{
    public Token PreviousToken { get; internal set; } = Token.Empty;
    public Token CurrentToken { get; internal set; } = Token.Empty;

    public char Character { get; internal set; }

    public int Pointer { get; internal set; }
    public SourceLocation Location { get; internal set; } = new(null, 1, 1, 1, 1);

    internal void Reset()
    {
        PreviousToken = Token.Empty;
        CurrentToken = Token.Empty;
        Character = (char)0;
        Pointer = 0;
        Location = new SourceLocation(null, 1, 1, 1, 1);
    }
}