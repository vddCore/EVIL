namespace EVIL.Core.Grammar;

using System.Globalization;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.StringInterpolation;
using EVIL.Core.Lexical;

public partial class Parser
{
    private ConstantExpression ConstantExpression()
    {
        var token = CurrentToken;

        switch (token.Type)
        {
            case TokenType.Minus:
            case TokenType.Number:
            {
                var (line, col) = (0, 0);
                var sign = 1;
                if (token.Type == TokenType.Minus)
                {
                    sign = -1;
                    (line, col) = Match(Token.Minus);
                    token = CurrentToken;
                    Match(Token.Number);
                }
                else
                {
                    (line, col) = Match(Token.Number);
                }

                return new NumberConstant(sign * double.Parse(token.Value))
                    { Line = line, Column = col };
            }
            case TokenType.NaN:
            {
                var (line, col) = Match(Token.NaN);

                return new NumberConstant(double.NaN)
                    { Line = line, Column = col };
            }
            case TokenType.Infinity:
            {
                var (line, col) = Match(Token.Infinity);

                return new NumberConstant(double.PositiveInfinity)
                    { Line = line, Column = col };
            }
            case TokenType.HexInteger:
            {
                var (line, col) = Match(Token.HexInteger);

                return new NumberConstant(long.Parse(token.Value, NumberStyles.HexNumber))
                    { Line = line, Column = col };
            }
            case TokenType.True:
            {
                var (line, col) = Match(Token.True);

                return new BooleanConstant(true)
                    { Line = line, Column = col };
            }
            case TokenType.False:
            {
                var (line, col) = Match(Token.False);

                return new BooleanConstant(false)
                    { Line = line, Column = col };
            }
            case TokenType.PlainString:
            {
                var (line, col) = Match(Token.PlainString);

                return new StringConstant(token.Value, false)
                    { Line = line, Column = col };
            }
            case TokenType.InterpolatedString:
            {
                var (line, col) = Match(Token.InterpolatedString);
                var segments = InterpolatedStringParser.ParseSegments(
                    token.Value,
                    line,
                    col,
                    ParseInterpolatedExpression
                );

                return new StringConstant(token.Value, true, segments)
                    { Line = line, Column = col };
            }
            case TokenType.Nil:
            {
                var (line, col) = Match(Token.Nil);

                return new NilConstant
                    { Line = line, Column = col };
            }
            case TokenType.NilTypeCode:
            {
                var (line, col) = Match(Token.NilTypeCode);
                    
                return new TypeCodeConstant(DynamicValueTypeCode.Nil)
                    { Line = line, Column = col };
            }
            case TokenType.NumberTypeCode:
            {
                var (line, col) = Match(Token.NumberTypeCode);
                    
                return new TypeCodeConstant(DynamicValueTypeCode.Number)
                    { Line = line, Column = col };
            }
            case TokenType.StringTypeCode:
            {
                var (line, col) = Match(Token.StringTypeCode);
                    
                return new TypeCodeConstant(DynamicValueTypeCode.String)
                    { Line = line, Column = col };
            }
            case TokenType.BooleanTypeCode:
            {
                var (line, col) = Match(Token.BooleanTypeCode);
                    
                return new TypeCodeConstant(DynamicValueTypeCode.Boolean)
                    { Line = line, Column = col };
            }
            case TokenType.TableTypeCode:
            {
                var (line, col) = Match(Token.TableTypeCode);
                    
                return new TypeCodeConstant(DynamicValueTypeCode.Table)
                    { Line = line, Column = col };
            }
            case TokenType.ArrayTypeCode:
            {
                var (line, col) = Match(Token.ArrayTypeCode);
                    
                return new TypeCodeConstant(DynamicValueTypeCode.Array)
                    { Line = line, Column = col };
            }
            case TokenType.FiberTypeCode:
            {
                var (line, col) = Match(Token.FiberTypeCode);
                    
                return new TypeCodeConstant(DynamicValueTypeCode.Fiber)
                    { Line = line, Column = col };
            }
            case TokenType.ChunkTypeCode:
            {
                var (line, col) = Match(Token.ChunkTypeCode);
                    
                return new TypeCodeConstant(DynamicValueTypeCode.Chunk)
                    { Line = line, Column = col };
            }
            case TokenType.ErrorTypeCode:
            {
                var (line, col) = Match(Token.ErrorTypeCode);

                return new TypeCodeConstant(DynamicValueTypeCode.Error)
                    { Line = line, Column = col };
            }
            case TokenType.TypeCodeTypeCode:
            {
                var (line, col) = Match(Token.TypeCodeTypeCode);
                    
                return new TypeCodeConstant(DynamicValueTypeCode.TypeCode)
                    { Line = line, Column = col };
            }
            case TokenType.NativeFunctionTypeCode:
            {
                var (line, col) = Match(Token.NativeFunctionTypeCode);
                    
                return new TypeCodeConstant(DynamicValueTypeCode.NativeFunction)
                    { Line = line, Column = col };
            }
            case TokenType.NativeObjectTypeCode:
            {
                var (line, col) = Match(Token.NativeObjectTypeCode);
                    
                return new TypeCodeConstant(DynamicValueTypeCode.NativeObject)
                    { Line = line, Column = col };
            }
            default:
            {
                throw new ParserException(
                    $"Unexpected token {token}",
                    (token.Line, token.Column)
                );
            }
        }
    }
}