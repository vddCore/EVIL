namespace EVIL.Core.Grammar;

using System.Collections.Generic;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Diagnostics;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Lexical;

public partial class Parser
{
    private ProgramNode Program()
    {
        var statementList = new List<Statement>();
        var useSection = true;

        if (CurrentToken == Token.Empty)
        {
            throw new ParserException(
                "Internal error: lexer is in an invalid state (current token is empty?).",
                new SourceLocation(FilePath, -1, -1)
            );
        }

        while (CurrentToken.Type != TokenType.EOF)
        {
            if (DiagnosticSink != null && DiagnosticSink.ErrorCount >= MaxErrors)
            {
                break;
            }

            try
            {
                var isUseStatement = CurrentToken.Type == TokenType.Use;
                if (isUseStatement && !useSection)
                {
                    throw new ParserException(
                        "`use' declarations must appear before every other statement.",
                        CurrentToken.Location with { FilePath = FilePath }
                    );
                }

                if (!isUseStatement)
                {
                    useSection = false;
                }

                statementList.Add(isUseStatement ? UseStatement() : Statement());
            }
            catch (ParserException pe) when (DiagnosticSink != null)
            {
                ReportParserException(pe);

                statementList.Add(
                    new DiagnosticNode(
                        pe.Message
                    ) { Location = pe.Location }
                );

                Synchronize();
            }
            catch (LexerException le) when (DiagnosticSink != null)
            {
                ReportLexerException(le);

                statementList.Add(
                    new DiagnosticNode(
                        le.Message
                    ) { Location = le.Location }
                );

                Synchronize();
            }
        }

        return new ProgramNode(statementList);
    }
}
