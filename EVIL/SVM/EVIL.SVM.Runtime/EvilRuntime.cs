namespace EVIL.SVM.Runtime;

using System;
using System.Collections.Generic;
using System.IO;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Marshaling;
using EVIL.SVM.Runtime.Extensions;
using EVIL.SVM.Runtime.Modules;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;
using Array = EVIL.VM.VIK.Collections.Array;

public sealed class EvilRuntime
{
    private readonly VirtualMachineBase _vm;

    private Table Global => _vm.Global;
    
    public MarshalingRegistry Marshaling => _vm.Marshal;

    public EvilRuntime(VirtualMachineBase vm)
    {
        _vm = vm;
        vm.ScriptModuleResolver ??= new DefaultScriptModuleResolver(vm);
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

    public void RegisterBuiltInGlobals(string? scriptPath = null)
    {
        _vm.Global["_G"] = _vm.Global;

        var resolver = new ConfigTemplateResolver();
        
        var evilHomeDir = AppContext.BaseDirectory
            .Replace('\\', '/')
            .TrimEnd('/');

        var appDataDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            .Replace('\\', '/')
            .TrimEnd('/');

        var scriptHomeDir = Environment.CurrentDirectory;
        var scriptFileName = "<unknown>";
        
        if (scriptPath != null)
        {
            scriptHomeDir = Path.GetDirectoryName(scriptPath);
            scriptFileName = Path.GetFileName(scriptPath);
        }

        _vm.Global["__SCRIPT_HOME"] = (
            scriptHomeDir ?? string.Empty
        ).Replace('\\', '/')
         .TrimEnd('/');
        
        _vm.Global["__SCRIPT_FILE"] = scriptFileName;

        resolver
            .Add("$SCRIPTHOME", () => scriptHomeDir!)
            .Add("$EVILHOME", () => evilHomeDir)
            .Add("$APPDATA", () => appDataDir);

        var importConfigPath = Path.Combine(
            AppContext.BaseDirectory,
            "config",
            "default.imports"
        );

        var nativeConfigPath = Path.Combine(
            AppContext.BaseDirectory,
            "config",
            "default.natives"
        );
        
        InitializeBuiltInConfig(importConfigPath, "__IMPORT_PATHS", resolver);
        InitializeBuiltInConfig(nativeConfigPath, "__NATIVE_PATHS", resolver);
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

    private void InitializeBuiltInConfig(string configPath, string globalKey, ConfigTemplateResolver resolver)
    {
        if (File.Exists(configPath))
        {
            var lines = File.ReadAllLines(configPath);
            var array = new Array(lines.Length);

            for (var i = 0; i < lines.Length; i++)
            {
                array[i] = resolver.Resolve(
                    ["$SCRIPTHOME", "$EVILHOME", "$APPDATA"],
                    lines[i]
                );
            }

            _vm.Global[globalKey] = array;
        }
    }
}