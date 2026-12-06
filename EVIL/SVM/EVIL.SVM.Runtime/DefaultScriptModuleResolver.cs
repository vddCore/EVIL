namespace EVIL.SVM.Runtime;

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Scripting;
using EVIL.VM.VIK.TypeSystem;

internal sealed class DefaultScriptModuleResolver(VirtualMachineBase vm) 
    : IScriptModuleResolver
{
    public DynamicValue Resolve(ScriptModuleRequest request)
    {
        var attemptedPaths = new List<string>();
        var filePath = ResolveFilePath(request, attemptedPaths);

        if (filePath == null)
        {
            throw new EvilRuntimeException(
                BuildNotFoundMessage(request.Specifier, attemptedPaths)
            );
        }

        var source = File.ReadAllText(filePath);
        
        Chunk chunk;
        try
        {
            chunk = new Compiler(new CompilerOptions
            {
                EnableAnalyzers = false
            }).Compile(source, filePath);
        }
        catch (CompilerException exception)
        {
            throw new EvilRuntimeException(
                $"Failed to compile imported EVIL script '{filePath}'.",
                exception
            );
        }

        return ExecuteModule(chunk);
    }

    private string? ResolveFilePath(
        ScriptModuleRequest request,
        List<string> attemptedPaths)
    {
        var requestingUnit = string.IsNullOrWhiteSpace(request.RequestingTranslationUnit)
            ? Environment.CurrentDirectory
            : Path.GetFullPath(request.RequestingTranslationUnit);
        
        var requestingDirectory = Directory.Exists(requestingUnit)
            ? requestingUnit
            : Path.GetDirectoryName(requestingUnit) ?? Environment.CurrentDirectory;

        if (IsPathSpecifier(request.Specifier))
        {
            var path = NormalizePath(request.Specifier);
            
            var localPath = FindFile(
                Path.Combine(requestingDirectory, path),
                attemptedPaths
            );
            
            if (localPath != null)
            {
                return localPath;
            }

            foreach (var importPath in GetImportPaths())
            {
                var importPathCandidate = FindFile(
                    Path.Combine(importPath, path),
                    attemptedPaths
                );
                
                if (importPathCandidate != null)
                {
                    return importPathCandidate;
                }
            }

            return null;
        }

        var modulePath = NormalizePath(
            request.Specifier.Replace('.', Path.DirectorySeparatorChar)
        );
        
        var localModulePath = FindModule(
            requestingDirectory,
            modulePath,
            attemptedPaths)
        ;
        
        if (localModulePath != null)
        {
            return localModulePath;
        }

        foreach (var importPath in GetImportPaths())
        {
            var importModulePath = FindModule(
                importPath,
                modulePath,
                attemptedPaths
            );
            
            if (importModulePath != null)
            {
                return importModulePath;
            }
        }

        return null;
    }

    private static string? FindModule(
        string basePath,
        string modulePath,
        List<string> attemptedPaths)
    {
        var moduleFilePath = Path.GetFullPath(Path.Combine(basePath, modulePath));

        return FindFile(moduleFilePath + ".vil", attemptedPaths)
               ?? FindFile(Path.Combine(moduleFilePath, "init.vil"), attemptedPaths)
               ?? FindFile(
                   Path.Combine(
                       moduleFilePath,
                       Path.GetFileName(moduleFilePath) + ".vil"
                   ),
                   attemptedPaths
               );
    }

    private IEnumerable<string> GetImportPaths()
    {
        var importPaths = vm.Global["__IMPORT_PATHS"];
        if (importPaths.Type != DynamicValueType.Array)
        {
            yield break;
        }

        var paths = importPaths.Array!;
        for (var i = 0; i < paths.Length; i++)
        {
            var path = paths[i];
            if (path.Type == DynamicValueType.String)
            {
                yield return path.String!;
            }
        }
    }

    private DynamicValue ExecuteModule(Chunk chunk)
    {
        var moduleVm = new VirtualMachine(
            vm.Global,
            marshal: vm.Marshal
        )
        {
            ScriptModuleResolver = vm.ScriptModuleResolver
        };

        Exception? executionException = null;
        var moduleFiber = moduleVm.Scheduler.CreateFiber(
            false,
            (_, exception) => executionException = exception
        );
        
        var schedulerTask = Task.Run(moduleVm.Scheduler.Run);

        try
        {
            moduleFiber.Schedule(chunk);
            moduleFiber.BlockUntilFinished();

            if (executionException != null)
            {
                ExceptionDispatchInfo.Capture(executionException).Throw();
            }

            return moduleFiber.TryPopValue(out var result)
                ? result
                : DynamicValue.Nil;
        }
        finally
        {
            moduleVm.Scheduler.Stop();
            schedulerTask.GetAwaiter().GetResult();
        }
    }
    
    private static string BuildNotFoundMessage(string specifier, List<string> attemptedPaths)
    {
        var attempts = attemptedPaths.Count == 0
            ? "  (no candidate paths)"
            : string.Join(
                Environment.NewLine,
                attemptedPaths.ConvertAll(path => $"  {path}")
            );

        return $"Unable to find imported EVIL script '{specifier}'. Attempted paths:{Environment.NewLine}{attempts}";
    }
    
    private static string? FindFile(string path, List<string> attemptedPaths)
    {
        var fullPath = Path.GetFullPath(path);
        attemptedPaths.Add(fullPath);
        return File.Exists(fullPath) ? fullPath : null;
    }

    private static bool IsPathSpecifier(string specifier)
        => Path.IsPathRooted(specifier)
           || specifier.StartsWith(".", StringComparison.Ordinal)
           || specifier.Contains('/')
           || specifier.Contains('\\')
           || Path.GetExtension(specifier).Equals(".vil", StringComparison.OrdinalIgnoreCase);

    private static string NormalizePath(string path)
        => path
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
}