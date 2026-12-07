namespace EVIL.Core.Grammar;

using System;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Lexical;

public partial class Parser
{
    private readonly Lexer _lexer;
        
    private uint _functionDescent;
    private uint _loopDescent;
    private int _ternaryDepth;

    public LexerState CurrentState => _lexer.State;
    public Token CurrentToken => CurrentState.CurrentToken;

    public IDiagnosticSink? DiagnosticSink { get; set; }
    public string? FilePath { get; set; }
    public int MaxErrors { get; set; } = 20;

    public Parser(IDiagnosticSink? diagnosticSink = null, string? filePath = null)
    {
        DiagnosticSink = diagnosticSink;
        FilePath = filePath;
        _lexer = new Lexer(diagnosticSink, filePath);
    }

    public ProgramNode Parse(string source)
    {
        _functionDescent = 0;
        _loopDescent = 0;
        _ternaryDepth = 0;
        _lexer.LoadSource(source);

        try
        {
            var programNode = Program();
            
            if (DiagnosticSink == null || DiagnosticSink.ErrorCount < MaxErrors)
            {
                Match(Token.EOF);
            }

            return programNode;
        }
        catch (ParserException exception) when (CurrentToken.Type == TokenType.EOF && !exception.IsIncomplete)
        {
            throw new ParserException(
                exception.Message,
                exception.Location,
                isIncomplete: true
            );
        }
    }

    public Expression ParseExpression(string expressionSource)
        => ParseExpression(expressionSource, new SourceLocation(FilePath, 1, 1));

    private Expression ParseExpression(string expressionSource, SourceLocation location)
    {
        _functionDescent = 0;
        _loopDescent = 0;
        _ternaryDepth = 0;
        _lexer.LoadSource(expressionSource, location);

        var expression = AssignmentExpression();
        Match(Token.EOF);

        return expression;
    }

    private Expression ParseInterpolatedExpression(string expressionSource, SourceLocation location)
    {
        var parser = new Parser(DiagnosticSink, FilePath)
        {
            MaxErrors = MaxErrors
        };

        try
        {
            return parser.ParseExpression(expressionSource, location);
        }
        catch (ParserException exception) when (FilePath != null && exception.Location.FilePath == null)
        {
            throw new ParserException(
                exception.Message,
                exception.Location with { FilePath = FilePath }
            );
        }
    }

    public void Synchronize()
    {
        if (CurrentToken.Type != TokenType.EOF)
        {
            _lexer.NextToken();
        }

        while (CurrentToken.Type != TokenType.EOF)
        {
            if (StateIsStatementDelimiter(CurrentToken))
            {
                if (CurrentToken.Type == TokenType.Semicolon)
                {
                    _lexer.NextToken();
                }
                return;
            }

            _lexer.NextToken();
        }
    }

    private static bool StateIsStatementDelimiter(Token token)
    {
        return token.Type switch
        {
            TokenType.Semicolon => true,
            TokenType.Use => true,
            TokenType.Val => true,
            TokenType.Rw => true,
            TokenType.Fn => true,
            TokenType.If => true,
            TokenType.While => true,
            TokenType.Do => true,
            TokenType.For => true,
            TokenType.Each => true,
            TokenType.Ret => true,
            TokenType.Throw => true,
            TokenType.Try => true,
            TokenType.RBrace => true,
            _ => false
        };
    }

    private void ReportParserException(ParserException pe)
    {
        var loc = pe.Location with { FilePath = FilePath ?? pe.Location.FilePath };

        DiagnosticSink?.Report(
            CompilerDiagnostics.SyntaxError.Create(loc, pe.Message)
        );
    }

    private void ReportLexerException(LexerException le)
    {
        var loc = le.Location with { FilePath = FilePath ?? le.Location.FilePath };

        DiagnosticSink?.Report(
            CompilerDiagnostics.LexicalError.Create(loc, le.Message)
        );
    }

    private T FunctionDescent<T>(Func<T> func) where T : AstNode
    {
        var loopDescent = _loopDescent;
        _loopDescent = 0;
        _functionDescent++;

        try
        {
            return func();
        }
        finally
        {
            _functionDescent--;
            _loopDescent = loopDescent;
        }
    }

    private T LoopDescent<T>(Func<T> func) where T : AstNode
    {
        _loopDescent++;
        var ret = func();
        _loopDescent--;

        return ret;
    }

    private SourceLocation Match(Token token, string? customErrorMessage = null)
    {
        var location = CurrentToken.Location with
        {
            FilePath = FilePath ?? CurrentToken.Location.FilePath
        };

        if (CurrentToken.Type != token.Type)
        {
            var expected = $"'{token.Value}'";
            if (string.IsNullOrEmpty(token.Value))
            {
                expected = WithArticle(token.Type.ToString());
            }

            var actual = $"'{CurrentToken.Value}'";
            if (string.IsNullOrEmpty(CurrentToken.Value))
            {
                actual = WithArticle(CurrentToken.Type.ToString());
            }

            if (customErrorMessage != null)
            {
                customErrorMessage = customErrorMessage
                    .Replace("$expected", expected)
                    .Replace("$actual", actual);
            }
            else
            {
                customErrorMessage = $"Expected {expected}, got {actual}.";
            }
                
            throw new ParserException(
                customErrorMessage,
                location
            );
        }

        _lexer.NextToken();
        
        return location;
    }

    private static string WithArticle(string word)
    {
        var result = word.ToLowerInvariant();

        return "aeiou".Contains(result[0])
            ? $"an {result}"
            : $"a {result}";
    }

    private static T WithSourceRange<T>(T node, Token startToken, Token endToken) where T : AstNode
    {
        var startLocation = startToken.Location;
        var endLocation = endToken.Location;
        
        node.Location = new SourceLocation(
            startLocation.FilePath ?? endLocation.FilePath,
            startLocation.Line,
            startLocation.Column,
            endLocation.EndLine,
            endLocation.EndColumn,
            startLocation.Offset,
            endLocation.Offset + endLocation.Length - startLocation.Offset
        );
        
        return node;
    }

    private static T WithSourceRange<T>(T node, SourceLocation location) where T : AstNode
    {
        node.Location = location;
        return node;
    }
}
