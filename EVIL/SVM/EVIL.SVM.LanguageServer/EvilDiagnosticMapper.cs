namespace EVIL.SVM.LanguageServer;

using System;
using System.Collections.Generic;
using System.Linq;
using EVIL.Core.Diagnostics;
using EVIL.SVM.TranslationEngine;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using Diagnostic = OmniSharp.Extensions.LanguageServer.Protocol.Models.Diagnostic;
using DiagnosticSeverity = OmniSharp.Extensions.LanguageServer.Protocol.Models.DiagnosticSeverity;
using Range = OmniSharp.Extensions.LanguageServer.Protocol.Models.Range;

internal static class EvilDiagnosticMapper
{
    public static IReadOnlyList<Diagnostic> Analyze(
        string text,
        string fileName,
        IReadOnlyList<string>? builtInSymbols = null)
    {
        var compiler = new Compiler(CompilerOptions.Default with
        {
            BuiltInSymbols = builtInSymbols
        });

        try
        {
            compiler.Compile(text, fileName);
        }
        catch (CompilerException)
        {
            /* ignore */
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
        
        var lineStarts = new List<int> { 0 };
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == '\n')
            {
                lineStarts.Add(index + 1);
            }
        }

        var location = diagnostic.Location;
        var start = ToPosition(location, [..lines]);

        Position end;
        if (location.IsSpan)
        {
            end = ToPosition(
                location with
                {
                    Line = location.EndLine,
                    Column = location.EndColumn
                },
                [..lines]
            );
        }
        else if (location.Length > 0)
        {
            var startOffset = GetOffset(
                start,
                [..lines],
                lineStarts,
                text.Length
            );
            
            var locationOffset = Math.Clamp(
                location.Offset,
                0,
                text.Length
            );
            
            var offsetPosition = ToPositionFromOffset(
                locationOffset, 
                [..lines],
                lineStarts,
                text.Length
            );
            
            if (offsetPosition.Line == start.Line 
                && offsetPosition.Character == start.Character)
            {
                startOffset = locationOffset;
            }

            var endOffset = (int)Math.Clamp(
                (long)startOffset + location.Length,
                0, 
                text.Length
            );
            
            end = ToPositionFromOffset(
                endOffset,
                [..lines],
                lineStarts,
                text.Length
            );
        }
        else
        {
            end = start;
        }

        if (end.Line < start.Line 
            || end.Line == start.Line
            && end.Character < start.Character)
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

    private static Position ToPosition(
        SourceLocation location,
        List<string> sourceLines)
    {
        if (location.Line <= 0 || location.Column <= 0)
        {
            return new Position(0, 0);
        }

        var lineIndex = Math.Clamp(location.Line - 1, 0, sourceLines.Count - 1);
        var character = Math.Clamp(location.Column - 1, 0, sourceLines[lineIndex].Length);
        return new Position(lineIndex, character);
    }

    private static int GetOffset(
        Position position,
        List<string> lines,
        List<int> lineStarts,
        int textLength)
    {
        var lineIndex = Math.Clamp(
            position.Line,
            0,
            lines.Count - 1
        );
        
        var character = Math.Clamp(
            position.Character,
            0,
            lines[lineIndex].Length
        );
        
        return Math.Clamp(
            lineStarts[lineIndex] + character,
            0,
            textLength
        );
    }

    private static Position ToPositionFromOffset(
        int offset,
        List<string> lines,
        List<int> lineStarts,
        int textLength)
    {
        var clampedOffset = Math.Clamp(
            offset,
            0,
            textLength
        );
        
        var lineIndex = 0;
        for (var index = 1; index < lineStarts.Count; index++)
        {
            if (lineStarts[index] > clampedOffset)
            {
                break;
            }

            lineIndex = index;
        }

        var character = Math.Clamp(
            clampedOffset - lineStarts[lineIndex],
            0,
            lines[lineIndex].Length
        );
        
        return new Position(
            lineIndex,
            character
        );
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