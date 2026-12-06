namespace EVIL.Core.Lexical;

using System;
using System.Globalization;
using System.Text;
using EVIL.Core.Diagnostics;

public class Lexer
{
    private const string HexAlphabet = "abcdefABCDEF0123456789";

    private string? _sourceCode;

    public LexerState State { get; private set; } = new();
    public IDiagnosticSink? DiagnosticSink { get; set; }
    public string? FilePath { get; set; }

    public Lexer(IDiagnosticSink? diagnosticSink = null, string? filePath = null)
    {
        DiagnosticSink = diagnosticSink;
        FilePath = filePath;
    }

    private void ReportLexerError(
        DiagnosticDescriptor descriptor,
        SourceLocation location,
        string fallbackMessage,
        params object[] args)
    {
        if (DiagnosticSink != null)
        {
            DiagnosticSink.Report(descriptor.Create(location, args));
        }
        else
        {
            var msg = args.Length > 0 
                ? string.Format(fallbackMessage, args) 
                : fallbackMessage;
            
            throw new LexerException(msg, location);
        }
    }

    public void LoadSource(string source)
    {
        LoadSource(
            source, 
            new SourceLocation(
                FilePath,
                1,
                1
            )
        );
    }

    public void LoadSource(string source, SourceLocation initialLocation)
    {
        ArgumentNullException.ThrowIfNull(source);

        _sourceCode = source;
        
        State.Reset();
        State.Location = initialLocation with
        {
            FilePath = initialLocation.FilePath ?? FilePath,
            EndLine = initialLocation.Line,
            EndColumn = initialLocation.Column,
            Length = 0
        };

        if (_sourceCode.Length != 0)
        {
            State.Character = _sourceCode[0];
        }

        NextToken();
    }

    public void NextToken()
    {
        EnsureSourceLoaded();

        while (true)
        {
            SkipWhitespace();

            State.PreviousToken = State.CurrentToken;
            var startLocation = State.Location;

            switch (State.Character)
            {
                case '.'
                when Peek() == '.' && Peek(2) == '.' && Peek(3) == '?':
                    Advance(3);
                    State.CurrentToken = Token.SafeSpread with { Location = startLocation };
                    break;

                case '.'
                when Peek() == '.' && Peek(2) == '.':
                    Advance(2);
                    State.CurrentToken = Token.Ellipsis with { Location = startLocation };
                    break;

                case '.'
                when Peek() == '.':
                    Advance();
                    State.CurrentToken = Token.Range with { Location = startLocation };
                    break;
                
                case '-'
                when Peek() == '>':
                    Advance();
                    State.CurrentToken = Token.RightArrow with { Location = startLocation };
                    break;
                
                case '-'
                when Peek() == '-':
                    Advance();
                    State.CurrentToken = Token.Decrement with { Location = startLocation };
                    break;
                
                case '-' 
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.AssignSubtract with { Location = startLocation };
                    break;
                
                case '-':
                    State.CurrentToken = Token.Minus with { Location = startLocation };
                    break;
                
                case '.' 
                when char.IsDigit(Peek()):
                    State.CurrentToken = WithSourceRange(GetDecimalNumber(), startLocation);
                    return;
                
                case '.':
                    State.CurrentToken = Token.Dot with { Location = startLocation };
                    break;
                
                case '+' 
                when Peek() == '+':
                    Advance();
                    State.CurrentToken = Token.Increment with { Location = startLocation };
                    break;
                
                case '+' 
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.AssignAdd with { Location = startLocation };
                    break;
                
                case '+':
                    State.CurrentToken = Token.Plus with { Location = startLocation };
                    break;
                
                case '*' 
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.AssignMultiply with { Location = startLocation };
                    break;
                
                case '*':
                    State.CurrentToken = Token.Asterisk with { Location = startLocation };
                    break;
                
                case '/' 
                when Peek() == '/':
                {
                    SkipLineComment();

                    if (State.Character != '\0')
                        Advance();
                    
                    continue;
                }
                
                case '/' 
                when Peek() == '*':
                    SkipBlockComment();

                    if (State.Character != '\0')
                        Advance();
                    
                    continue;

                case '/' 
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.AssignDivide with { Location = startLocation };
                    break;
                
                case '/':
                    State.CurrentToken = Token.Slash with { Location = startLocation };
                    break;
                
                case '?' 
                when Peek() == '?' && Peek(2) == '=':
                    Advance();
                    Advance();
                    State.CurrentToken = Token.AssignCoalesce with { Location = startLocation };
                    break;
                
                case '?'
                when Peek() == '?':
                    Advance();
                    State.CurrentToken = Token.DoubleQuestionMark with { Location = startLocation };
                    break;
                
                case '?'
                when Peek() == '.':
                    Advance();
                    State.CurrentToken = Token.Elvis with { Location = startLocation };
                    break;
                
                case '?'
                when Peek() == '[':
                    Advance();
                    State.CurrentToken = Token.ElvisArray with { Location = startLocation };
                    break;
                
                case '?'
                when Peek() == ':':
                    Advance();
                    State.CurrentToken = Token.SafeColon with { Location = startLocation };
                    break;
                
                case '?'
                when Peek() == '(':
                    Advance();
                    State.CurrentToken = Token.ElvisInvocation with { Location = startLocation };
                    break;
                
                case '?':
                    State.CurrentToken = Token.QuestionMark with { Location = startLocation };
                    break;
                
                case '%' 
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.AssignModulo with { Location = startLocation };
                    break;
                
                case '%':
                    State.CurrentToken = Token.Modulo with { Location = startLocation };
                    break;
                
                case '=' 
                when Peek() == '>':
                    Advance();
                    State.CurrentToken = Token.Associate with { Location = startLocation };
                    break;
                
                case '='
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.Equal with { Location = startLocation };
                    break;
                
                case '=':
                    State.CurrentToken = Token.Assign with { Location = startLocation };
                    break;
                
                case '<' 
                when Peek() == '=' && Peek(2) == '=' && Peek(3) == '>':
                    Advance(3);
                    State.CurrentToken = Token.DeepEqual with { Location = startLocation };
                    break;
                
                case '<' 
                when Peek() == '!' && Peek(2) == '=' && Peek(3) == '>':
                    Advance(3);
                    State.CurrentToken = Token.DeepNotEqual with { Location = startLocation };
                    break;

                case '<' 
                when Peek() == '-':
                {
                    var hasTrailingMinus = Peek(2) == '-';
                    Advance();
                    
                    State.CurrentToken = Token.LeftArrow with { Location = startLocation };
                    State.CurrentToken.SetTag(
                        "HasTrailingMinus",
                        hasTrailingMinus
                    );
                    
                    break;
                }
                
                case '<'
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.LessThanOrEqual with { Location = startLocation };
                    break;
                
                case '<'
                when Peek() == '<':
                {
                    Advance();
                    
                    if (Peek() == '=')
                    {
                        Advance();
                        State.CurrentToken = Token.AssignShiftLeft with { Location = startLocation };
                    }
                    else
                    {
                        State.CurrentToken = Token.ShiftLeft with { Location = startLocation };
                    }

                    break;
                }
                
                case '<':
                    State.CurrentToken = Token.LessThan with { Location = startLocation };
                    break;
                
                case '>'
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.GreaterThanOrEqual with { Location = startLocation };
                    break;
                
                case '>'
                when Peek() == '>':
                {
                    Advance();
                    if (Peek() == '=')
                    {
                        Advance();
                        State.CurrentToken = Token.AssignShiftRight with { Location = startLocation };
                    }
                    else
                    {
                        State.CurrentToken = Token.ShiftRight with { Location = startLocation };
                    }

                    break;
                }
                
                case '>':
                    State.CurrentToken = Token.GreaterThan with { Location = startLocation };
                    break;
                
                case '&' 
                when Peek() == '&':
                    Advance();
                    State.CurrentToken = Token.LogicalAnd with { Location = startLocation };
                    break;
                
                case '&' 
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.AssignBitwiseAnd with { Location = startLocation };
                    break;
                
                case '&':
                    State.CurrentToken = Token.BitwiseAnd with { Location = startLocation };
                    break;
                
                case '|' 
                when Peek() == '|':
                    Advance();
                    State.CurrentToken = Token.LogicalOr with { Location = startLocation };
                    break;
                
                case '|'
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.AssignBitwiseOr with { Location = startLocation };
                    break;
                
                case '|':
                    State.CurrentToken = Token.BitwiseOr with { Location = startLocation };
                    break;
                
                case '^'
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.AssignBitwiseXor with { Location = startLocation };
                    break;
                
                case '^':
                    State.CurrentToken = Token.BitwiseXor with { Location = startLocation };
                    break;
                
                case '~':
                    State.CurrentToken = Token.BitwiseNot with { Location = startLocation };
                    break;
                
                case ',':
                    State.CurrentToken = Token.Comma with { Location = startLocation };
                    break;
                
                case ':'
                when Peek() == ':':
                    Advance();
                    State.CurrentToken = Token.DoubleColon with { Location = startLocation };
                    break;
                
                case ':':
                    State.CurrentToken = Token.Colon with { Location = startLocation };
                    break;
                
                case ';':
                    State.CurrentToken = Token.Semicolon with { Location = startLocation };
                    break;
                
                case '(':
                    State.CurrentToken = Token.LParenthesis with { Location = startLocation };
                    break;
                
                case ')':
                    State.CurrentToken = Token.RParenthesis with { Location = startLocation };
                    break;
                
                case '!' 
                when Peek() == 'i' && Peek(2) == 'n' && !IsLegalIdentifierCharacter(Peek(3)):
                    Advance(2);
                    State.CurrentToken = Token.NotIn with { Location = startLocation };
                    break;
                
                case '!'
                when Peek() == 'i' && Peek(2) == 's' && !IsLegalIdentifierCharacter(Peek(3)):
                    Advance(2);
                    State.CurrentToken = Token.IsNot with { Location = startLocation };
                    break;
                
                case '!'
                when Peek() == '=':
                    Advance();
                    State.CurrentToken = Token.NotEqual with { Location = startLocation };
                    break;
                
                case '!':
                    State.CurrentToken = Token.LogicalNot with { Location = startLocation };
                    break;
                
                case '[':
                    State.CurrentToken = Token.LBracket with { Location = startLocation };
                    break;
                
                case ']':
                    State.CurrentToken = Token.RBracket with { Location = startLocation };
                    break;
                
                case '{':
                    State.CurrentToken = Token.LBrace with { Location = startLocation };
                    break;
                
                case '}':
                    State.CurrentToken = Token.RBrace with { Location = startLocation };
                    break;
                
                case (char)0:
                    State.CurrentToken = Token.EOF with { Location = startLocation };
                    break;
                
                case '"':
                case '\'':
                    State.CurrentToken = GetString() with { Location = startLocation };
                    break;
                
                case '#'
                when Peek() == '[':
                    Advance();
                    State.CurrentToken = Token.AttributeList with { Location = startLocation };
                    break;
                
                case '#':
                    State.CurrentToken = Token.Length with { Location = startLocation };
                    break;
                
                case '@':
                    State.CurrentToken = Token.AsString with { Location = startLocation };
                    break;
                
                case '$':
                    State.CurrentToken = Token.AsNumber with { Location = startLocation };
                    break;

                default:
                {
                    if (char.IsLetter(State.Character) || State.Character == '_')
                    {
                        State.CurrentToken = WithSourceRange(GetIdentifierOrKeyword(), startLocation);
                        return;
                    }

                    if (char.IsDigit(State.Character))
                    {
                        if (State.Character == '0')
                        {
                            if (Peek() == 'x')
                            {
                                Advance(2);

                                State.CurrentToken = WithSourceRange(GetHexNumber(), startLocation);
                                return;
                            }
                        }

                        State.CurrentToken = WithSourceRange(GetDecimalNumber(), startLocation);
                        return;
                    }
                }

                ReportLexerError(
                    CompilerDiagnostics.UnexpectedCharacter,
                    CurrentCharacterLocation(),
                    "Unexpected token '{0}'",
                    State.Character
                );
                
                Advance();
                continue;
            }
            if (State.Character != '\0')
            {
                Advance();
            }

            State.CurrentToken = WithSourceRange(
                State.CurrentToken, 
                startLocation
            );
            
            break;
        }
    }

    public Token PeekToken(int howFar)
    {
        EnsureSourceLoaded();

        var prevState = State with { };
        var token = Token.Empty;

        for (var i = 0; i < howFar; i++)
        {
            NextToken();
            token = State.CurrentToken;
        }

        State = prevState;
        return token;
    }

    private void EnsureSourceLoaded()
    {
        if (_sourceCode is null)
            throw new InvalidOperationException("No source has been loaded.");
    }

    private Token GetHexNumber()
    {
        var number = string.Empty;

        while (IsLegalHexNumberCharacter(State.Character))
        {
            number += State.Character;
            Advance();
        }

        if (number.Length == 0)
        {
            ReportLexerError(
                CompilerDiagnostics.MalformedNumericConstant,
                CurrentCharacterLocation(),
                "Malformed numeric constant '{0}'.",
                "0x"
            );

            return Token.CreateHexInteger("0");
        }

        return Token.CreateHexInteger(number);
    }

    private Token GetDecimalNumber()
    {
        var number = string.Empty;

        bool foundDecimal = false;
        bool foundExponent = false;
        
        if (!char.IsDigit(State.Character) && State.Character != '.')
        {
            ReportLexerError(
                CompilerDiagnostics.UnexpectedCharacter,
                CurrentCharacterLocation(),
                "Character `{0}` was unexpected at this time.",
                State.Character
            );
            
            return Token.CreateNumber("0");
        }

        while (true)
        {
            if (char.IsDigit(State.Character))
            {
                number += State.Character;
                Advance();
            }
            else if (State.Character == '.' && Peek() == '.')
            {
                break;
            }
            else if (State.Character == '.')
            {
                if (foundDecimal)
                {
                    ReportLexerError(
                        CompilerDiagnostics.MalformedNumericConstant,
                        CurrentCharacterLocation(),
                        "Unexpected second decimal point."
                    );
                    Advance();
                    continue;
                }

                foundDecimal = true;
                number += State.Character;
                
                Advance();
            }
            else if (State.Character is 'e' or 'E')
            {
                if (foundExponent)
                {
                    ReportLexerError(
                        CompilerDiagnostics.MalformedNumericConstant,
                        CurrentCharacterLocation(),
                        "Unexpected second exponent."
                    );
                    Advance();
                    continue;
                }

                foundExponent = true;
                number += State.Character;
                Advance();

                if (State.Character is '+' or '-')
                {
                    number += State.Character;
                    Advance();
                }

                if (!char.IsDigit(State.Character))
                {
                    ReportLexerError(
                        CompilerDiagnostics.MalformedNumericConstant,
                        CurrentCharacterLocation(),
                        "Malformed exponent.",
                        number
                    );

                    return Token.CreateNumber("0");
                }
            }
            else
            {
                break;
            }
        }

        try
        {
            return Token.CreateNumber(number);
        }
        catch (FormatException)
        {
            ReportLexerError(
                CompilerDiagnostics.MalformedNumericConstant,
                CurrentCharacterLocation(),
                "Malformed numeric constant `{0}`.",
                number
            );
            
            return Token.CreateNumber("0");
        }
    }

    private Token GetIdentifierOrKeyword()
    {
        var str = string.Empty;

        while (IsLegalIdentifierCharacter(State.Character))
        {
            str += State.Character;
            Advance();
        }

        return str switch
        {
            "fn" => Token.Fn,
            "loc" => Token.Loc,
            "for" => Token.For,
            "while" => Token.While,
            "do" => Token.Do,
            "rw" => Token.Rw,
            "val" => Token.Val,
            "as" => Token.As,
            "use" => Token.Use,
            "in" => Token.In,
            "if" => Token.If,
            "is" => Token.Is,
            "elif" => Token.Elif,
            "else" => Token.Else,
            "break" => Token.Break,
            "skip" => Token.Skip,
            "by" => Token.By,
            "ret" => Token.Ret,
            "true" => Token.True,
            "false" => Token.False,
            "nil" => Token.Nil,
            "typeof" => Token.TypeOf,
            "nameof" => Token.NameOf,
            "try" => Token.Try,
            "catch" => Token.Catch,
            "throw" => Token.Throw,
            "yield" => Token.Yield,
            "each" => Token.Each,
            "array" => Token.Array,
            "self" => Token.Self,
            "error" => Token.Error,
            "retry" => Token.Retry,
            "with" => Token.With,
            "Infinity" => Token.Infinity,
            "NaN" => Token.NaN,
            "Nil" => Token.NilTypeCode,
            "Number" => Token.NumberTypeCode,
            "String" => Token.StringTypeCode,
            "Boolean" => Token.BooleanTypeCode,
            "Table" => Token.TableTypeCode,
            "Array" => Token.ArrayTypeCode,
            "Fiber" => Token.FiberTypeCode,
            "Error" => Token.ErrorTypeCode,
            "Function" or "Fn" => Token.ChunkTypeCode,
            "Type" => Token.TypeCodeTypeCode,
            "NativeFunction" => Token.NativeFunctionTypeCode,
            "NativeObject" => Token.NativeObjectTypeCode,
            "Extension" => Token.ExtensionTypeCode,
            _ => Token.CreateIdentifier(str)
        };
    }

    private static bool IsLegalIdentifierCharacter(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_';
    }

    private static bool IsLegalHexNumberCharacter(char c)
    {
        return HexAlphabet.Contains(c);
    }

    private Token GetString()
    {
        var startLocation = State.Location;

        var str = string.Empty;
        var delimiter = State.Character;

        if (delimiter != '"' && delimiter != '\'')
        {
            ReportLexerError(
                CompilerDiagnostics.UnexpectedCharacter,
                CurrentCharacterLocation(),
                "Strings can only be delimited by '' or \"\"."
            );
            return Token.CreatePlainString(string.Empty);
        }

        Advance();

        while (State.Character != delimiter)
        {
            switch (State.Character)
            {
                case (char)0:
                {
                    ReportLexerError(
                        CompilerDiagnostics.UnterminatedString,
                        SourceRangeFrom(startLocation),
                        "Unterminated string."
                    );
                    return delimiter == '\'' ? Token.CreatePlainString(str) : Token.CreateInterpolatedString(str);
                }

                case '\\':
                {
                    Advance();

                    switch (State.Character)
                    {
                        case 'a':
                            str += '\a';
                            break;
                        
                        case 'b':
                            str += '\b';
                            break;
                        
                        case 'f':
                            str += '\f';
                            break;
                        
                        case 'n':
                            str += '\n';
                            break;
                        
                        case 'r':
                            str += '\r';
                            break;
                        
                        case 't':
                            str += '\t';
                            break;
                        
                        case 'x':
                        case 'u':
                            Advance();
                            str += GetUnicodeSequence();
                            continue;
                        
                        case 'v':
                            str += '\v';
                            break;
                        
                        case '"':
                            str += '"';
                            break;
                        
                        case '\'':
                            str += '\'';
                            break;
                        
                        case '\\':
                            str += '\\';
                            break;

                        case '$':
                        {
                            if (delimiter == '"')
                            {
                                str += "\\$";
                            }
                            else
                            {
                                str += '$';
                            }

                            break;
                        }

                        default:
                        {
                            ReportLexerError(
                                CompilerDiagnostics.UnexpectedCharacter,
                                CurrentCharacterLocation(),
                                "Unrecognized escape sequence."
                            );
                            str += State.Character;
                            break;
                        }
                    }

                    Advance();
                    continue;
                }

                case '$' when delimiter == '"' && Peek() == '{':
                {
                    str += "${";
                    Advance(2);

                    var braceDepth = 1;
                    while (braceDepth > 0 && State.Character != (char)0)
                    {
                        if (State.Character == '\\')
                        {
                            str += State.Character;
                            Advance();
                            
                            if (State.Character != (char)0)
                            {
                                str += State.Character;
                                Advance();
                            }
                            
                            continue;
                        }

                        if (State.Character == '/' && Peek() == '/')
                        {
                            str += "//";
                            Advance(2);
                            
                            while (State.Character != '\n' && State.Character != (char)0)
                            {
                                str += State.Character;
                                Advance();
                            }
                            
                            continue;
                        }

                        if (State.Character == '/' && Peek() == '*')
                        {
                            str += "/*";
                            Advance(2);
                            
                            while (State.Character != (char)0)
                            {
                                if (State.Character == '*' && Peek() == '/')
                                {
                                    str += "*/";
                                    Advance(2);
                                    break;
                                }

                                str += State.Character;
                                Advance();
                            }
                            
                            continue;
                        }

                        if (State.Character is '"' or '\'')
                        {
                            var quote = State.Character;
                            str += quote;
                            Advance();

                            while (State.Character != quote && State.Character != (char)0)
                            {
                                if (State.Character == '\\')
                                {
                                    str += State.Character;
                                    Advance();
                                    
                                    if (State.Character != (char)0)
                                    {
                                        str += State.Character;
                                        Advance();
                                    }
                                    
                                    continue;
                                }

                                str += State.Character;
                                Advance();
                            }

                            if (State.Character == quote)
                            {
                                str += quote;
                                Advance();
                            }
                            
                            continue;
                        }

                        if (State.Character == '{')
                        {
                            braceDepth++;
                            str += '{';
                            Advance();
                            
                            continue;
                        }

                        if (State.Character == '}')
                        {
                            braceDepth--;
                            str += '}';
                            Advance();
                            
                            continue;
                        }

                        str += State.Character;
                        Advance();
                    }

                    if (braceDepth > 0)
                    {
                        ReportLexerError(
                            CompilerDiagnostics.UnterminatedInterpolatedExpression,
                            SourceRangeFrom(startLocation),
                            "Unterminated expression in interpolated string."
                        );
                    }

                    continue;
                }

                default:
                {
                    str += State.Character;
                    Advance();
                    break;
                }
            }
        }

        if (delimiter == '\'')
        {
            return Token.CreatePlainString(str);
        }

        // '"'
        return Token.CreateInterpolatedString(str);
    }

    private char GetUnicodeSequence()
    {
        var sb = new StringBuilder();

        for (var i = 0; i < 4; i++)
        {
            if (HexAlphabet.Contains(State.Character))
            {
                sb.Append(State.Character);
                Advance();
            }
            else
            {
                ReportLexerError(
                    CompilerDiagnostics.UnexpectedCharacter,
                    CurrentCharacterLocation(),
                    "Invalid universal character code."
                );
                return '?';
            }
        }

        return (char)int.Parse(
            sb.ToString(),
            NumberStyles.HexNumber
        );
    }

    private void SkipLineComment()
    {
        while (State.Character != '\n' && State.Character != (char)0)
            Advance();
    }

    private void SkipBlockComment()
    {
        var startLocation = State.Location;
        Advance(2);

        while (State.Character != '\0')
        {
            if (State.Character == '*' && Peek() == '/')
            {
                Advance();
                return;
            }

            Advance();
        }

        ReportLexerError(
            CompilerDiagnostics.UnterminatedComment,
            startLocation,
            "Unterminated block comment."
        );
    }

    private void SkipWhitespace()
    {
        while (char.IsWhiteSpace(State.Character) || State.Character == 0xFEFF)
            Advance();
    }

    private char Peek(int howFar = 1)
    {
        if (State.Pointer + howFar >= _sourceCode!.Length)
            return (char)0;

        return _sourceCode[State.Pointer + howFar];
    }

    private string PeekString(int length = 1)
    {
        var sb = new StringBuilder();

        for (var i = 1; i <= length; i++)
        {
            if (State.Pointer + i >= _sourceCode!.Length)
                break;

            sb.Append(_sourceCode[State.Pointer + i]);
        }

        return sb.ToString();
    }

    private void Advance(int howFar = 1)
    {
        for (var i = 0; i < howFar; i++)
        {
            var location = State.Location;
            
            var hasCharacter = State.Character != '\0' 
                            && State.Pointer < _sourceCode!.Length;
            
            var nextLocation = State.Character == '\n'
                ? location with { Line = location.Line + 1, Column = 1 }
                : location with { Column = location.Column + 1 };

            State.Location = nextLocation with
            {
                EndLine = nextLocation.Line,
                EndColumn = nextLocation.Column,
                Offset = location.Offset + (hasCharacter ? 1 : 0),
                Length = 0
            };

            if (State.Pointer + 1 < _sourceCode!.Length)
            {
                State.Pointer++;
                State.Character = _sourceCode[State.Pointer];
            }
            else
            {
                State.Character = '\0';
            }
        }
    }

    private Token WithSourceRange(Token token, SourceLocation startLocation)
        => token with { Location = SourceRangeFrom(startLocation) };

    private SourceLocation SourceRangeFrom(SourceLocation startLocation)
    {
        var endLocation = State.Location;
        return new SourceLocation(
            startLocation.FilePath ?? FilePath,
            startLocation.Line,
            startLocation.Column,
            endLocation.Line,
            endLocation.Column,
            startLocation.Offset,
            endLocation.Offset - startLocation.Offset
        );
    }

    private SourceLocation CurrentCharacterLocation()
    {
        var location = State.Location;
        var length = State.Character == '\0' ? 0 : 1;
        return location with
        {
            FilePath = location.FilePath ?? FilePath,
            EndLine = location.Line,
            EndColumn = location.Column + length,
            Length = length
        };
    }
}