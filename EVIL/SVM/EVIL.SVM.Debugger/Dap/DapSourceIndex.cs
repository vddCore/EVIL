namespace EVIL.SVM.Debugger.Dap;

using System;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using EVIL.SVM.Runtime;

internal sealed class DapSourceIndex
{
    private readonly ConcurrentDictionary<string, int> _sourceReferenceByPath = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<int, string> _sourceContentByReference = new();
    private int _nextSourceReference;

    public void Reset()
    {
        _sourceReferenceByPath.Clear();
        _sourceContentByReference.Clear();
        _nextSourceReference = 0;
    }

    public int? TryGetBuiltInSourceReference(string sourcePath)
    {
        const string prefix = "builtin::";
        if (!sourcePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var sourceReference = _sourceReferenceByPath.GetOrAdd(sourcePath, path =>
        {
            var resourceName = path[prefix.Length..];
            using var stream = typeof(EvilRuntime).Assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
            {
                return 0;
            }

            using var reader = new StreamReader(stream);
            var content = reader.ReadToEnd();
            var reference = Interlocked.Increment(ref _nextSourceReference);
            _sourceContentByReference[reference] = content;
            return reference;
        });

        return sourceReference > 0 ? sourceReference : null;
    }

    public bool TryGetSourceContent(
        int sourceReference,
        [NotNullWhen(true)] out string? content)
    {
        return _sourceContentByReference.TryGetValue(sourceReference, out content);
    }
}