namespace EVIL.Core.Grammar;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Lexical;

public partial class Parser
{
    private readonly List<TokenType> _equalityOperators =
    [
        TokenType.Equal,
        TokenType.NotEqual,
        TokenType.DeepEqual,
        TokenType.DeepNotEqual
    ];

    private Expression EqualityExpression()
    {
        var node = RelationalExpression();
        var token = CurrentToken;

        while (_equalityOperators.Contains(token.Type))
        {
            switch (token.Type)
            {
                case TokenType.Equal:
                {
                    var location = Match(Token.Equal);
                    
                    node = new BinaryExpression(
                        node,
                        RelationalExpression(),
                        BinaryOperationType.Equal
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.NotEqual:
                {
                    var location = Match(Token.NotEqual);
                    
                    node = new BinaryExpression(
                        node, 
                        RelationalExpression(),
                        BinaryOperationType.NotEqual
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.DeepEqual:
                {
                    var location = Match(Token.DeepEqual);
                    
                    node = new BinaryExpression(
                        node,
                        RelationalExpression(),
                        BinaryOperationType.DeepEqual
                    ) { Location = location };
                    
                    break;
                }
                
                case TokenType.DeepNotEqual:
                {
                    var location = Match(Token.DeepNotEqual);
                    
                    node = new BinaryExpression(
                        node,
                        RelationalExpression(),
                        BinaryOperationType.DeepNotEqual
                    ) { Location = location };
                    
                    break;
                }
            }

            token = CurrentToken;
        }

        return node;
    }
}