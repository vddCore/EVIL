namespace EVIL.Assessment.Tests.Core.Lexical;

using EVIL.Core.Lexical;
using Shouldly;

public abstract class LexerTestBase
{
    protected Lexer _lexer = null!;
    protected Token CurrentToken => _lexer.State.CurrentToken;

    [SetUp]
    public virtual void Setup()
    {
        _lexer = new Lexer();
    }

    [TearDown]
    public virtual void Teardown()
    {
        _lexer = null!;
    }

    protected void Expect(params Token[] tokens)
    {
        foreach (var token in tokens)
        {
            CurrentToken.ShouldBe(token);
            _lexer.NextToken();
        }
    }

    protected void ExpectLocated(Token token, int line, int column)
    {
        CurrentToken.ShouldBe(token);
        CurrentToken.Location.Line.ShouldBe(line);
        CurrentToken.Location.Column.ShouldBe(column);
        _lexer.NextToken();
    }
}