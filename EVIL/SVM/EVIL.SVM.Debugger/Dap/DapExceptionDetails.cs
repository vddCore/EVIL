namespace EVIL.SVM.Debugger.Dap;

using System.Collections.Generic;
using System.Text.Json.Serialization;

internal sealed class DapExceptionDetails(
    string message,
    string typeName,
    string fullTypeName,
    string? stackTrace,
    IReadOnlyList<DapExceptionDetails> innerException)
{
    [JsonPropertyName("message")]
    public string Message { get; } = message;

    [JsonPropertyName("typeName")]
    public string TypeName { get; } = typeName;

    [JsonPropertyName("fullTypeName")]
    public string FullTypeName { get; } = fullTypeName;

    [JsonPropertyName("stackTrace")]
    public string? StackTrace { get; } = stackTrace;

    [JsonPropertyName("innerException")]
    public IReadOnlyList<DapExceptionDetails> InnerException { get; } = innerException;
}