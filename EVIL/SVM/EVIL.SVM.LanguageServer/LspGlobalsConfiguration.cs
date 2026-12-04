namespace EVIL.SVM.LanguageServer;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

public static class LspGlobalsConfiguration
{
    public static IReadOnlyList<string> Load(string path)
    {
        string json;

        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception exception) when (
            exception is IOException
                or UnauthorizedAccessException
                or ArgumentException
                or NotSupportedException
        )
        {
            throw new InvalidOperationException(
                $"Unable to read LSP globals configuration at '{path}'.",
                exception
            );
        }

        try
        {
            var symbols = JsonSerializer.Deserialize<string[]>(json)
                          ?? throw new JsonException("The root value must be an array of symbol names.");
            
            var uniqueSymbols = new HashSet<string>(StringComparer.Ordinal);

            for (var index = 0; index < symbols.Length; index++)
            {
                var symbol = symbols[index];
                if (string.IsNullOrWhiteSpace(symbol))
                {
                    throw new JsonException($"Entry {index} must be a non-empty symbol name.");
                }

                if (!string.Equals(symbol, symbol.Trim(), StringComparison.Ordinal))
                {
                    throw new JsonException($"Entry {index} must not contain surrounding whitespace.");
                }

                if (!IsValidIdentifier(symbol))
                {
                    throw new JsonException($"Entry {index} is not a valid EVIL identifier.");
                }

                if (!uniqueSymbols.Add(symbol))
                {
                    throw new JsonException($"Entry {index} duplicates the symbol '{symbol}'.");
                }
            }

            return Array.AsReadOnly(symbols);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(
                $"Invalid LSP globals configuration at '{path}': {exception.Message}",
                exception
            );
        }
    }

    private static bool IsValidIdentifier(string symbol)
    {
        if (!char.IsLetter(symbol[0]) && symbol[0] != '_')
        {
            return false;
        }

        for (var index = 1; index < symbol.Length; index++)
        {
            if (!char.IsLetterOrDigit(symbol[index]) && symbol[index] != '_')
            {
                return false;
            }
        }

        return true;
    }
}