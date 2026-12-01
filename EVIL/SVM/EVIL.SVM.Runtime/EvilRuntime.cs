namespace EVIL.SVM.Runtime;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Marshaling;
using EVIL.SVM.Runtime.Extensions;
using EVIL.SVM.Runtime.Modules;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;
using Array = EVIL.VM.VIK.Collections.Array;

public sealed class EvilRuntime(VirtualMachineBase vm)
{
    public MarshalingRegistry Marshaling => vm.Marshal;

    private readonly Compiler _compiler = new(new CompilerOptions
    {
        EnableAnalyzers = false
    });

    private Table Global => vm.Global;

    public void RegisterBuiltInFunctions()
    {
        var scriptResourcePrefix = $"{typeof(EvilRuntime).Namespace}.ScriptBuiltins.";
        var scriptNames = Assembly
            .GetExecutingAssembly()
            .GetManifestResourceNames()
            .Where(x => x.StartsWith(scriptResourcePrefix, StringComparison.Ordinal));

        foreach (var scriptName in scriptNames)
        {
            using var stream = Assembly
                .GetExecutingAssembly()
                .GetManifestResourceStream(scriptName)!;

            using var streamReader = new StreamReader(stream);
            var fileName = $"builtin::{scriptName}";
                
            try
            {
                var text = streamReader.ReadToEnd();
                var root = _compiler.Compile(text, fileName);
                vm.MainFiber.Schedule(root);
            }
            catch (CompilerException e)
            {
                throw new EvilRuntimeException($"Failed to compile the built-in script '{fileName}'.", e);  
            }
        }
    }

    public List<RuntimeModule> RegisterBuiltInModules()
    {
        var modules = new List<RuntimeModule>
        {
            RegisterModule<ArrayModule>(out _),
            RegisterModule<ConvertModule>(out _),
            RegisterModule<CoreModule>(out _),
            RegisterModule<DebugModule>(out _),
            RegisterModule<EvilModule>(out _),
            RegisterModule<FsModule>(out _),
            RegisterModule<IoModule>(out _),
            RegisterModule<MathModule>(out _),
            RegisterModule<StringModule>(out _),
            RegisterModule<TableModule>(out _),
            RegisterModule<TimeModule>(out _)
        };

        return modules;
    }

    public void RegisterBuiltInGlobals(string scriptPath)
    {
        vm.Global["_G"] = vm.Global;

        vm.Global["__SCRIPT_HOME"] = (
            Path.GetDirectoryName(scriptPath) ?? string.Empty
        ).Replace('\\', '/');
        

        vm.Global["__SCRIPT_FILE"] = Path.GetFileName(scriptPath);

        var importConfigPath = Path.Combine(
            AppContext.BaseDirectory,
            "config",
            "default.imports"
        );

        var evilHomeDir = AppContext.BaseDirectory
            .Replace('\\', '/')
            .TrimEnd('/');

        var appDataDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            .Replace('\\', '/')
            .TrimEnd('/');

        if (File.Exists(importConfigPath))
        {
            var lines = File.ReadAllLines(importConfigPath);
            var array = new Array(lines.Length);

            for (var i = 0; i < lines.Length; i++)
            {
                array[i] = lines[i]
                    .Replace("$EVILHOME", evilHomeDir)
                    .Replace("$APPDATA", appDataDir);
            }

            vm.Global["__IMPORT_PATHS"] = array;
        }
    }

    public T RegisterModule<T>(out DynamicValue table) where T : RuntimeModule, new()
    {
        var module = new T();
            
        table = module.AttachTo(Global);
        module.Registered(this);
            
        return module;
    }

    public RuntimeModule RegisterModule(Type type, out DynamicValue table)
    {
        var module = (RuntimeModule)Activator.CreateInstance(type)!;
        table = module.AttachTo(Global);

        return module;
    }

    public DynamicValue Register(string fullyQualifiedName, DynamicValue value, bool replaceIfExists = true)
        => Global.SetUsingPath<PropertyTable>(fullyQualifiedName, value, replaceIfExists);
}