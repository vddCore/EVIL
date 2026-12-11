namespace EVIL.SVM.Runtime;

using System;
using System.Collections.Generic;
using System.Data;

public sealed class ConfigTemplateResolver
{
    private readonly Dictionary<string, Func<string>> _generators = [];

    public ConfigTemplateResolver Add(string templateKey, Func<string> generator)
    {
        if (!_generators.TryAdd(templateKey, generator))
        {
            throw new DuplicateNameException(templateKey);
        }

        return this;
    }

    public string Resolve(string[] templateKeys, string sourceString)
    {
        var resultString = sourceString;
        
        foreach (var templateKey in templateKeys)
        {
            if (!_generators.TryGetValue(templateKey, out var generator))
            {
                continue;
            }
            
            resultString = resultString.Replace(templateKey, generator());
        }
        
        return resultString;
    }
}