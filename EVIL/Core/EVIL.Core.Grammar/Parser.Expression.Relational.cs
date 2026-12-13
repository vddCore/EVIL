namespace EVIL.Core.Grammar;

using System.Linq;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Lexical;

public partial class Parser
{
    private static readonly TokenType[] _comparisonOperators =
    [
        TokenType.LessThan,
        TokenType.LeftArrow,
        TokenType.GreaterThan,
        TokenType.LessThanOrEqual,
        TokenType.GreaterThanOrEqual,
        TokenType.In,
        TokenType.NotIn,
        TokenType.Is,
        TokenType.IsNot
    ];

    private Expression RelationalExpression()
    {
        var node = ShiftExpression();
        var token = CurrentToken;

        while (_comparisonOperators.Contains(token.Type))
        {
            switch (token.Type)
            {
                case TokenType.LessThan:
                {
                    var location = Match(Token.LessThan);
                    
                    node = new BinaryExpression(
                        node,
                        ShiftExpression(),
                        BinaryOperationType.Less
                    ) { Location = location };
                    
                    break;
                }

                case TokenType.LeftArrow:
                {
                    var hasTrailingMinus = CurrentToken.GetTag<bool>(
                        "HasTrailingMinus"
                    );
                    
                    var location = Match(Token.LeftArrow);
                    
                    Expression right;
                    if (hasTrailingMinus)
                    {
                        Match(Token.Minus);
                        
                        right = ShiftExpressionFrom(
                            PatternExpression(
                                DecrementExpression(
                                    location with
                                    {
                                        Column = location.Column + 1,
                                        Offset = location.Offset + 1,
                                        Length = location.Length - 1
                                    }
                                )
                            )
                        );
                    }
                    else
                    {
                        var negativeOperand = new UnaryExpression(
                            PrefixExpression(),
                            UnaryOperationType.Minus
                        ) { 
                            Location = location with 
                            {
                                Column = location.Column + 1,
                                Offset = location.Offset + 1,
                                Length = location.Length - 1
                            }
                        };
                        
                        right = ShiftExpressionFrom(
                            PatternExpression(
                                negativeOperand
                            )
                        );
                    }

                    node = new BinaryExpression(
                        node,
                        right,
                        BinaryOperationType.Less
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.GreaterThan:
                {
                    var location = Match(Token.GreaterThan);
                    node = new BinaryExpression(
                        node, 
                        ShiftExpression(),
                        BinaryOperationType.Greater
                    ) { Location = location };
                    break;
                }
                
                case TokenType.LessThanOrEqual:
                {
                    var location = Match(Token.LessThanOrEqual);
                    
                    node = new BinaryExpression(
                        node,
                        ShiftExpression(),
                        BinaryOperationType.LessOrEqual
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.GreaterThanOrEqual:
                {
                    var location = Match(Token.GreaterThanOrEqual);
                    
                    node = new BinaryExpression(
                        node,
                        ShiftExpression(),
                        BinaryOperationType.GreaterOrEqual
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.In:
                {
                    var location = Match(Token.In);
                    
                    node = new BinaryExpression(
                        node,
                        ShiftExpression(),
                        BinaryOperationType.ExistsIn
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.NotIn:
                {
                    var location = Match(Token.NotIn);
                    
                    node = new BinaryExpression(
                        node,
                        ShiftExpression(),
                        BinaryOperationType.DoesNotExistIn
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.Is or TokenType.IsNot:
                {
                    var location = SourceLocation.None;

                    var invert = false;

                    if (token.Type == TokenType.Is)
                    {
                        location = Match(Token.Is);
                    }
                    else
                    {
                        location = Match(Token.IsNot);
                        invert = true;
                    }

                    ExtensionTypeNode? extensionTypeReference = null;
                    TypeCodeConstant typeCodeConstant;

                    if (CurrentToken.Type == TokenType.ExtensionTypeCode
                        && _lexer.PeekToken(1).Type == TokenType.LessThan)
                    {
                        extensionTypeReference = ParseExtensionTypeReference();
                        typeCodeConstant = new TypeCodeConstant(DynamicValueTypeCode.Extension)
                        {
                            Location = extensionTypeReference.Location
                        };
                    }
                    else
                    {
                        var right = ConstantExpression();

                        if (right is not TypeCodeConstant typeCode)
                        {
                            throw new ParserException(
                                "Expected a type code constant.",
                                right.Location
                            );
                        }

                        typeCodeConstant = typeCode;
                    }

                    StringConstant? managedTypeName = null;
                    if (typeCodeConstant.Value == DynamicValueTypeCode.NativeObject)
                    {
                        if (CurrentToken.Type == TokenType.PlainString 
                            || CurrentToken is { Type: TokenType.InterpolatedString })
                        {
                            var constant = ConstantExpression();
                        
                            if (constant is not StringConstant stringConstant)
                            {
                                throw new ParserException(
                                    "Expected a string or an interpolated string.",
                                    constant.Location
                                );
                            }
                        
                            managedTypeName = stringConstant;
                        }
                    }

                    node = new IsExpression(
                        node,
                        typeCodeConstant,
                        managedTypeName,
                        extensionTypeReference,
                        invert
                    ) { Location = location };
                    
                    break;
                }
            }

            token = CurrentToken;
        }

        return node;
    }
}