namespace EVIL.Core.Grammar;

using System.Linq;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Grammar.StringInterpolation;
using EVIL.Core.Lexical;

public partial class Parser
{
    private UseStatement UseStatement()
    {
        var location = Match(Token.Use);
        var specifierToken = CurrentToken;
        string specifier;

        switch (specifierToken.Type)
        {
            case TokenType.PlainString:
            {
                Match(Token.PlainString);
                specifier = specifierToken.Value;
                break;
            }

            case TokenType.InterpolatedString:
            {
                var stringLocation = Match(Token.InterpolatedString);
                var segments = InterpolatedStringParser.ParseSegments(
                    specifierToken.Value,
                    stringLocation,
                    ParseInterpolatedExpression
                );

                if (segments.Any(segment => segment.Kind == InterpolatedSegmentKind.Expression))
                {
                    throw new ParserException(
                        "A `use' specifier cannot contain interpolations.",
                        stringLocation
                    );
                }

                specifier = string.Concat(segments.Select(segment => segment.Text));
                break;
            }

            default:
            {
                throw new ParserException(
                    "Expected a string specifier after `use'.",
                    CurrentToken.Location with { FilePath = FilePath }
                );
            }
        }

        IdentifierNode? alias = null;
        if (CurrentToken.Type == TokenType.As)
        {
            Match(Token.As);
            alias = Identifier();
        }

        Match(Token.Semicolon);

        return new UseStatement(
            specifier,
            alias
        ) { Location = location };
    }
}