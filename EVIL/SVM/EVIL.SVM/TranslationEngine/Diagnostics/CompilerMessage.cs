namespace EVIL.SVM.TranslationEngine.Diagnostics;

using System.Collections.Generic;
using System.Text;
using EVIL.Core.Diagnostics;

public sealed record CompilerMessage(
    CompilerMessageSeverity Severity,
    string Message,
    SourceLocation Location = default,
    int MessageCode = 0,
    IReadOnlyList<RelatedLocation>? RelatedLocations = null
)
{
    public Diagnostic ToDiagnostic()
    {
        var diagSeverity = Severity switch
        {
            CompilerMessageSeverity.Verbose => DiagnosticSeverity.Info,
            CompilerMessageSeverity.Warning => DiagnosticSeverity.Warning,
            CompilerMessageSeverity.Fatal => DiagnosticSeverity.Fatal,
            CompilerMessageSeverity.InternalFailure => DiagnosticSeverity.InternalError,
            _ => DiagnosticSeverity.Error
        };

        var descriptor = new DiagnosticDescriptor(
            MessageCode > 0 ? $"EV{MessageCode:D4}" : "EV0000",
            Severity.ToString(),
            Message,
            DiagnosticCategory.CodeGen,
            diagSeverity
        );

        return new Diagnostic(descriptor, Location, diagSeverity, Message, null, RelatedLocations);
    }

    public static CompilerMessage FromDiagnostic(Diagnostic diagnostic)
    {
        var severity = diagnostic.Severity switch
        {
            DiagnosticSeverity.Hidden or DiagnosticSeverity.Info => CompilerMessageSeverity.Verbose,
            DiagnosticSeverity.Warning => CompilerMessageSeverity.Warning,
            DiagnosticSeverity.Error or DiagnosticSeverity.Fatal => CompilerMessageSeverity.Fatal,
            DiagnosticSeverity.InternalError => CompilerMessageSeverity.InternalFailure,
            _ => CompilerMessageSeverity.Fatal
        };

        var code = 0;
        if (diagnostic.Id.StartsWith("EV") && int.TryParse(diagnostic.Id.Substring(2), out var parsedCode))
        {
            code = parsedCode;
        }

        return new CompilerMessage(
            severity,
            diagnostic.Message,
            diagnostic.Location,
            code,
            diagnostic.RelatedLocations
        );
    }

    public override string ToString()
    {
        var sb = new StringBuilder();

        if (MessageCode > 0)
        {
            sb.Append($"EV{MessageCode:D4}");
        }

        sb.Append($" :: {Severity}");
        if (Location.Line > 0)
        {
            sb.Append($" :: line {Location.Line}");

            if (Location.Column > 0)
            {
                sb.Append($", column {Location.Column}");
            }
        }
            
        if (!string.IsNullOrEmpty(Location.FilePath))
        {
            sb.Append($" :: {Location.FilePath}");
        }
            
        sb.Append($" :: {Message}");
        return sb.ToString();
    }
}
