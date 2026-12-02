namespace EVIL.VM.VIK.TypeSystem;

using System;

internal static class DynamicValueExtensionIdValidator
{
    internal static void Validate(string? extensionId, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(extensionId))
        {
            throw new ArgumentException(
                "An extension value must have a non-empty extension identifier.",
                parameterName
            );
        }

        if (!IsValid(extensionId))
        {
            throw new ArgumentException(
                "Invalid dynamic value extension type name.",
                parameterName
            );
        }
    }

    internal static void Validate(IDynamicValueExtension extension, string parameterName)
    {
        if (extension.ValueType == DynamicValueType.Extension)
        {
            Validate(extension.ExtensionId, parameterName);
        }
    }

    private static bool IsValid(string extensionId)
    {
        if (!char.IsAsciiLetter(extensionId[0]))
        {
            return false;
        }

        for (var index = 1; index < extensionId.Length; index++)
        {
            if (!char.IsAsciiLetter(extensionId[index]) 
                && !char.IsAsciiDigit(extensionId[index]))
            {
                return false;
            }
        }

        return true;
    }
}