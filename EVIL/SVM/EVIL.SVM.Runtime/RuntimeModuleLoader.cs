namespace EVIL.SVM.Runtime;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

public class RuntimeModuleLoader
{
    private const string RuntimeModuleExtensionPattern = "*.evrm.dll";

    private readonly EvilRuntime _runtime;
    
    
    public RuntimeModuleLoader(EvilRuntime runtime)
    {
        _runtime = runtime;
    }
    
    public virtual List<RuntimeModule> RegisterUserRuntimeModules(string[] lookupDirectoryPaths)
    {
        var modules = new List<RuntimeModule>();
        
        foreach (var dirPath in lookupDirectoryPaths)
        {
            var filePaths = Directory.GetFiles(dirPath, $"{RuntimeModuleExtensionPattern}");

            foreach (var filePath in filePaths)
            {
                try
                {
                    var assembly = Assembly.LoadFrom(filePath);
                    
                    var types = assembly.GetExportedTypes().Where(
                        t => t.IsAssignableTo(
                            typeof(RuntimeModule)
                        )
                    );

                    foreach (var type in types)
                    {
                        modules.Add(_runtime.RegisterModule(type, out _));
                    }
                }
                catch (Exception e)
                {
                    throw new RuntimeModuleLoadException("Failed to load a user runtime module.", e, filePath);
                }
            }
        }

        return modules;
    }
}