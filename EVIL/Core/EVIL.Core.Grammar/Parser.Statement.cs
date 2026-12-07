namespace EVIL.Core.Grammar;

using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private Statement Statement()
    {
        var token = CurrentToken;
        Statement node;

        switch (token.Type)
        {
            case TokenType.AttributeList:
            case TokenType.Fn:
            case TokenType.Loc:
            {
                return FnStatement();
            }
            
            case TokenType.If:
            {
                node = IfStatement();
                break;
            }
            
            case TokenType.For:
            {
                node = ForStatement();
                break;
            }
            
            case TokenType.While:
            {
                node = WhileStatement();
                break;
            }
            
            case TokenType.Each:
            {
                node = EachStatement();
                break;
            }
            
            case TokenType.LBrace:
            {
                node = BlockStatement();
                break;
            }
            
            case TokenType.Do:
            {
                node = DoWhileStatement();
                Match(Token.Semicolon);
                break;
            }
            
            case TokenType.Rw:
            {
                node = ReadWriteValStatement();
                Match(Token.Semicolon);
                break;
            }
            
            case TokenType.Val:
            {
                node = ValStatement(false);
                Match(Token.Semicolon);
                break;
            }

            case TokenType.Use:
            {
                throw new ParserException(
                    "`use' declarations are only allowed at the beginning of a translation unit.",
                    token.Location with { FilePath = FilePath }
                );
            }
            
            case TokenType.Try:
            {
                node = TryStatement();
                break;
            }
            
            case TokenType.Retry:
            {
                node = RetryStatement();
                break;
            }
            
            case TokenType.Throw:
            {
                node = ThrowStatement();
                Match(Token.Semicolon);
                break;
            }
            
            case TokenType.Increment:
            case TokenType.Decrement:
            {
                node = ExpressionStatement(PrefixExpression());
                Match(Token.Semicolon);
                break;
            }
            
            case TokenType.Ret:
            {
                node = ReturnStatement();
                Match(Token.Semicolon);
                break;
            }
            
            case TokenType.Skip:
            {
                node = SkipStatement();
                Match(Token.Semicolon);
                break;
            }
            
            case TokenType.Break:
            {
                node = BreakStatement();
                Match(Token.Semicolon);
                break;
            }
            
            default:
            {
                node = new ExpressionStatement(AssignmentExpression());
                Match(Token.Semicolon);
                break;
            }
        }

        return node;
    }
    
    // i seriously have no idea where else
    // can i put this without making a new file
    // for one method.
    //
    private IdentifierNode? OptionalLoopLabel()
    {
        if (CurrentToken != Token.DoubleColon)
        {
            return null;
        }

        Match(Token.DoubleColon);
        return Identifier();
    }
}