namespace EVIL.SVM.FE.LanguageServer;

using System;
using System.Collections.Generic;
using System.Linq;
using EVIL.SVM.TranslationEngine;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using Range = OmniSharp.Extensions.LanguageServer.Protocol.Models.Range;

internal static class EvilDiagnosticMapper
{
    public static IReadOnlyList<Diagnostic> Analyze(string text, string fileName)
    {
        var compiler = new Compiler(CompilerOptions.Default);

        try
        {
            compiler.Compile(text, fileName);
        }
        catch (CompilerException)
        {
        }

        return compiler.Log.Diagnostics
            .Select(diagnostic => Map(diagnostic, text))
            .ToArray();
    }

    public static Diagnostic Map(Core.Diagnostics.Diagnostic diagnostic, string text)
    {
        var lines = text.Split('\n')
                        .Select(line => line.TrimEnd('\r'))
                        .ToArray();
        
        var start = ToPosition(
            diagnostic.Location.Line,
            diagnostic.Location.Column,
            lines
        );
        
        var end = diagnostic.Location.IsSpan
            ? ToPosition(diagnostic.Location.EndLine, diagnostic.Location.EndColumn, lines)
            : diagnostic.Location.Line > 0 && diagnostic.Location.Column > 0
                ? ToPosition(start.Line + 1, start.Character + 2, lines)
                : start;

        if (end.Line < start.Line || end.Line == start.Line && end.Character < start.Character)
        {
            end = start;
        }

        return new Diagnostic
        {
            Range = new Range(start, end),
            Severity = MapSeverity(diagnostic.Severity),
            Code = diagnostic.Id,
            Source = "EVIL",
            Message = diagnostic.Message
        };
    }

    private static Position ToPosition(int line, int column, IReadOnlyList<string> sourceLines)
    {
        if (line <= 0 || column <= 0)
        {
            return new Position(0, 0);
        }

        var lineIndex = Math.Clamp(line - 1, 0, sourceLines.Count - 1);
        var character = Math.Clamp(column - 1, 0, sourceLines[lineIndex].Length);
        return new Position(lineIndex, character);
    }

    private static DiagnosticSeverity MapSeverity(Core.Diagnostics.DiagnosticSeverity severity)
    {
        return severity switch
        {
            Core.Diagnostics.DiagnosticSeverity.Hidden => DiagnosticSeverity.Hint,
            Core.Diagnostics.DiagnosticSeverity.Info => DiagnosticSeverity.Information,
            Core.Diagnostics.DiagnosticSeverity.Warning => DiagnosticSeverity.Warning,
            _ => DiagnosticSeverity.Error
        };
    }
}