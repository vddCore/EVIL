namespace EVIL.Core.Grammar;

using System.Collections.Generic;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Diagnostics;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;

public partial class Parser
{
    private BlockStatement BlockStatement()
    {
        var openingToken = CurrentToken;
        var location = Match(Token.LBrace);
        var statements = new List<Statement>();
        
        while (CurrentToken.Type != TokenType.RBrace)
        {
            if (CurrentToken.Type == TokenType.EOF)
            {
                throw new ParserException(
                    $"Unexpected EOF in a block statement. Unmatched '{{' on line {location.Line}, column {location.Column}.",
                    CurrentToken.Location with { FilePath = FilePath }
                );
            }

            if (DiagnosticSink != null)
            {
                if (DiagnosticSink.ErrorCount >= MaxErrors)
                {
                    break;
                }

                try
                {
                    statements.Add(
                        Statement()
                    );
                }
                catch (ParserException pe)
                {
                    ReportParserException(pe);
                    
                    statements.Add(
                        new DiagnosticNode(
                            pe.Message
                        ) { Location = pe.Location }
                    );
                    
                    Synchronize();
                }
                catch (LexerException le)
                {
                    ReportLexerException(le);
                    
                    statements.Add(
                        new DiagnosticNode(
                            le.Message
                        ) { Location = le.Location }
                    );
                    
                    Synchronize();
                }
            }
            else
            {
                statements.Add(Statement());
            }
        }
        
        var closingToken = CurrentToken;
        Match(Token.RBrace);

        return WithSourceRange(
            new BlockStatement(
                statements
            ) { Location = location },
            openingToken,
            closingToken
        );
    }
}
