namespace EVIL.SVM;

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;
using EVIL.VM.VIK.TypeSystem;

internal static class ModuleInitializer
{
    [DllImport("ntdll")]
    private static extern int NtSetTimerResolution(
        ulong desiredResolution,
        bool setResolution,
        ref ulong currentResolution
    );
        
    [ModuleInitializer]
    public static void Initialize()
    {           
        DynamicValueExtensionRegistry.Register<NativeFunctionDelegate>(
            function => new NativeFunction(function)
        );
        
        if (OperatingSystem.IsWindows())
        {
            ulong res = 0;
            NtSetTimerResolution(1, true, ref res);
        }
    }
}