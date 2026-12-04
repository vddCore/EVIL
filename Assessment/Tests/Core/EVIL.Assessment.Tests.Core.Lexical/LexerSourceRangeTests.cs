namespace EVIL.Assessment.Tests.Core.Lexical;

using EVIL.Core.Lexical;
using Shouldly;

public class LexerSourceRangeTests : LexerTestBase
{
    [Test]
    public void NextToken_TransformedString_CapturesRawSourceExtent()
    {
        _lexer.LoadSource("'a\\n' +=");

        CurrentToken.Value.ShouldBe("a\n");
        CurrentToken.Location.ShouldBe(new(null, 1, 1, 1, 6, 0, 5));

        _lexer.NextToken();

        CurrentToken.ShouldBe(Token.AssignAdd);
        CurrentToken.Location.ShouldBe(new(null, 1, 7, 1, 9, 6, 2));
    }

    [Test]
    public void NextToken_CrLfMultilineString_PreservesSourceExtent()
    {
        _lexer.LoadSource("\"a\r\nb\"");

        CurrentToken.Location.ShouldBe(new(null, 1, 1, 2, 3, 0, 6));
    }

    [Test]
    public void NextToken_EmptySource_ProducesZeroWidthEofToken()
    {
        _lexer.LoadSource(string.Empty);

        CurrentToken.Type.ShouldBe(TokenType.EOF);
        CurrentToken.Location.ShouldBe(new(null, 1, 1, 1, 1, 0, 0));
    }
}