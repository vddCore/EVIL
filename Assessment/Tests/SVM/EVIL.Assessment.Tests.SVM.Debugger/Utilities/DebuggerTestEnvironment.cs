namespace EVIL.Assessment.Tests.SVM.Debugger.Utilities;

using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.Runtime;
using EVIL.SVM.TranslationEngine;

internal static class DebuggerTestEnvironment
{
    public static (VirtualMachine VM, EvilRuntime Runtime, Compiler Compiler) Create()
    {
        var vm = new VirtualMachine();
        var runtime = new EvilRuntime(vm);
        runtime.RegisterBuiltInModules();
        runtime.RegisterBuiltInFunctions();
        var compiler = new Compiler();
        return (vm, runtime, compiler);
    }
}
