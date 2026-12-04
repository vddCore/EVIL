namespace EVIL.Core.Grammar;

using System.Globalization;
using EVIL.Core.Diagnostics;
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
                var startToken = token;
                var endToken = token;
                var location = SourceLocation.None;
                var sign = 1;
                
                if (token.Type == TokenType.Minus)
                {
                    sign = -1;
                    location = Match(Token.Minus);
                    token = CurrentToken;
                    endToken = token;
                    
                    Match(Token.Number);
                }
                else
                {
                    location = Match(Token.Number);
                }

                if (!double.TryParse(
                        token.Value,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out var number
                    ))
                {
                    throw new ParserException(
                        $"Malformed numeric constant '{token.Value}'.",
                        token.Location with { FilePath = FilePath }
                    );
                }

                return WithSourceRange(
                    new NumberConstant(
                        sign * number
                    ) { Location = location },
                    startToken,
                    endToken
                );
            }
            
            case TokenType.NaN:
            {
                var location = Match(Token.NaN);
                
                return WithSourceRange(
                    new NumberConstant(
                        double.NaN
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.Infinity:
            {
                var location = Match(Token.Infinity);
                
                return WithSourceRange(
                    new NumberConstant(
                        double.PositiveInfinity
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.HexInteger:
            {
                var location = Match(Token.HexInteger);

                if (!long.TryParse(
                        token.Value,
                        NumberStyles.HexNumber,
                        CultureInfo.InvariantCulture,
                        out var number
                    ))
                {
                    throw new ParserException(
                        $"Hexadecimal numeric constant '0x{token.Value}' is outside the supported range.",
                        token.Location with { FilePath = FilePath }
                    );
                }
                
                return WithSourceRange(
                    new NumberConstant(
                        number
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.True:
            {
                var location = Match(Token.True);
                
                return WithSourceRange(
                    new BooleanConstant(
                        true
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.False:
            {
                var location = Match(Token.False);
                
                return WithSourceRange(
                    new BooleanConstant(
                        false
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.PlainString:
            {
                var location = Match(Token.PlainString);
                
                return WithSourceRange(
                    new StringConstant(
                        token.Value,
                        false
                    ) { Location = location }, 
                    token,
                    token
                );
            }
            
            case TokenType.InterpolatedString:
            {
                var location = Match(Token.InterpolatedString);
                
                var segments = InterpolatedStringParser.ParseSegments(
                    token.Value,
                    location,
                    ParseInterpolatedExpression
                );

                return WithSourceRange(
                    new StringConstant(
                        token.Value,
                        true,
                        segments
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.Nil:
            {
                var location = Match(Token.Nil);
                
                return WithSourceRange(
                    new NilConstant { Location = location }, 
                    token,
                    token
                );
            }
            
            case TokenType.NilTypeCode:
            {
                var location = Match(Token.NilTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.Nil
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.NumberTypeCode:
            {
                var location = Match(Token.NumberTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.Number
                    ) { Location = location }, 
                    token,
                    token
                );
            }
            
            case TokenType.StringTypeCode:
            {
                var location = Match(Token.StringTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.String
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.BooleanTypeCode:
            {
                var location = Match(Token.BooleanTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.Boolean
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.TableTypeCode:
            {
                var location = Match(Token.TableTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.Table
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.ArrayTypeCode:
            {
                var location = Match(Token.ArrayTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.Array
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.FiberTypeCode:
            {
                var location = Match(Token.FiberTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.Fiber
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.ChunkTypeCode:
            {
                var location = Match(Token.ChunkTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.Chunk
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.ErrorTypeCode:
            {
                var location = Match(Token.ErrorTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.Error
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.TypeCodeTypeCode:
            {
                var location = Match(Token.TypeCodeTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.TypeCode
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.NativeFunctionTypeCode:
            {
                var location = Match(Token.NativeFunctionTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.NativeFunction
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            case TokenType.NativeObjectTypeCode:
            {
                var location = Match(Token.NativeObjectTypeCode);
                
                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.NativeObject
                    ) { Location = location },
                    token,
                    token
                );
            }

            case TokenType.ExtensionTypeCode:
            {
                var location = Match(Token.ExtensionTypeCode);

                return WithSourceRange(
                    new TypeCodeConstant(
                        DynamicValueTypeCode.Extension
                    ) { Location = location },
                    token,
                    token
                );
            }
            
            default:
            {
                throw new ParserException(
                    $"Unexpected token {token}",
                    token.Location with { FilePath = FilePath }
                );
            }
        }
    }
}