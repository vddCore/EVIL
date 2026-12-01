namespace EVIL.Core.Grammar;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private static readonly List<TokenType> _assignmentOperators =
    [
        TokenType.Assign,
        TokenType.AssignAdd,
        TokenType.AssignSubtract,
        TokenType.AssignMultiply,
        TokenType.AssignDivide,
        TokenType.AssignModulo,
        TokenType.AssignBitwiseAnd,
        TokenType.AssignBitwiseOr,
        TokenType.AssignBitwiseXor,
        TokenType.AssignShiftLeft,
        TokenType.AssignShiftRight,
        TokenType.AssignCoalesce
    ];

    private Expression AssignmentExpression()
    {
        var node = ConditionalExpression();
        var token = CurrentToken;
            
        while (_assignmentOperators.Contains(token.Type))
        {
            if (node is IndexerExpression { IsRange: true }
                or IndexerExpression { IsFromEndIndex: true })
            {
                throw new ParserException(
                    "Range and from-end indexers are not assignable.",
                    node.Location
                );
            }

            if (node.IsConstant)
            {
                throw new ParserException(
                    "Left-hand side of an assignment must be an assignable entity.",
                    _lexer.State.Location with { FilePath = FilePath }
                );
            }

            switch (token.Type)
            {
                case TokenType.Assign:
                {
                    var location = Match(Token.Assign);
                    
                    node = new AssignmentExpression(
                        node, 
                        AssignmentExpression(),
                        AssignmentOperationType.Direct
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.AssignAdd:
                {
                    var location = Match(Token.AssignAdd);
                    
                    node = new AssignmentExpression(
                        node,
                        AssignmentExpression(),
                        AssignmentOperationType.Add
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.AssignSubtract:
                {
                    var location = Match(Token.AssignSubtract);
                    
                    node = new AssignmentExpression(
                        node,
                        AssignmentExpression(),
                        AssignmentOperationType.Subtract
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.AssignMultiply:
                {
                    var location = Match(Token.AssignMultiply);
                    
                    node = new AssignmentExpression(
                        node,
                        AssignmentExpression(),
                        AssignmentOperationType.Multiply
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.AssignDivide:
                {
                    var location = Match(Token.AssignDivide);
                    
                    node = new AssignmentExpression(
                        node,
                        AssignmentExpression(),
                        AssignmentOperationType.Divide
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.AssignModulo:
                {
                    var location = Match(Token.AssignModulo);
                    
                    node = new AssignmentExpression(
                        node,
                        AssignmentExpression(),
                        AssignmentOperationType.Modulo
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.AssignBitwiseAnd:
                {
                    var location = Match(Token.AssignBitwiseAnd);
                    
                    node = new AssignmentExpression(
                        node,
                        AssignmentExpression(),
                        AssignmentOperationType.BitwiseAnd
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.AssignBitwiseOr:
                {
                    var location = Match(Token.AssignBitwiseOr);
                    
                    node = new AssignmentExpression(
                        node,
                        AssignmentExpression(),
                        AssignmentOperationType.BitwiseOr
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.AssignBitwiseXor:
                {
                    var location = Match(Token.AssignBitwiseXor);
                    
                    node = new AssignmentExpression(
                        node,
                        AssignmentExpression(),
                        AssignmentOperationType.BitwiseXor
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.AssignShiftRight:
                {
                    var location = Match(Token.AssignShiftRight);

                    node = new AssignmentExpression(
                        node,
                        AssignmentExpression(),
                        AssignmentOperationType.ShiftRight
                    ) { Location = location };
                        
                    break;
                }
                
                case TokenType.AssignShiftLeft:
                {
                    var location = Match(Token.AssignShiftLeft);
                    
                    node = new AssignmentExpression(
                        node,
                        AssignmentExpression(),
                        AssignmentOperationType.ShiftLeft
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.AssignCoalesce:
                {
                    var location = Match(Token.AssignCoalesce);
                    
                    node = new AssignmentExpression(
                        node, 
                        AssignmentExpression(),
                        AssignmentOperationType.Coalesce
                    ) { Location = location };
                    
                    break;
                }
            }

            token = CurrentToken;
        }

        return node;
    }
}