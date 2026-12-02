namespace EVIL.Assessment.Tests.SVM.Language;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EVIL.Assessment.Tests.SVM.Language.TestModules;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;
using EVIL.VM.VIK.Concurrency;
using EVIL.VM.VIK.TypeSystem;

public class Test
{
    private readonly Chunk _chunk;
    private bool _processingCrash;
    private bool _readyToProcessCrash;

    public Fiber Fiber { get; }

    public bool CallsAnyAsserts { get; private set; }

    public bool Successful { get; private set; } = true;
    public string ErrorMessage { get; private set; } = string.Empty;
    public Exception? Exception { get; private set; }
    public Dictionary<int, List<string>> FiberStackTraces { get; private set; } = new();

    public Test(VirtualMachine vm, Chunk chunk)
    {
        _chunk = chunk;
        Fiber = vm.Scheduler.CreateFiber(
            true,
            TestCrashHandler,
            (Dictionary<string, ClosureContext>)vm.MainFiber.ClosureContexts
        );

        Fiber.SetOnNativeFunctionInvoke(OnNativeFunctionInvoke);
    }

    public async Task Run()
    {
        Fiber.Schedule(_chunk);

        while (Fiber.State != FiberState.Crashed
               && Fiber.State != FiberState.Finished)
        {
            await Task.Delay(TimeSpan.FromMicroseconds(1));
        }
        
        if (Fiber.State == FiberState.Crashed)
        {
            _processingCrash = true;
            _readyToProcessCrash = true;
        }
    }

    public async Task WaitForCleanup()
    {
        while (_processingCrash)
        {
            await Task.Delay(TimeSpan.FromMicroseconds(1));
        }

        Fiber.DeImmunize();
    }

    private async void TestCrashHandler(Fiber fiber, Exception exception)
    {
        while (!_readyToProcessCrash)
        {
            await Task.Delay(TimeSpan.FromMicroseconds(1));
        }
        
        Successful = false;

        if (exception is UserUnhandledExceptionException uuee)
        {
            if (uuee.EvilExceptionObject.Type == DynamicValueType.Error)
            {
                var e = uuee.EvilExceptionObject.GetExtensionValue<Error>()!;
                if (e["__should_have_thrown"] == true)
                {
                    CallsAnyAsserts = true;

                    if (e["__threw"] == true)
                    {
                        Successful = true;
                    }
                    else
                    {
                        ErrorMessage = "Expected function to throw, but it was successful.";
                    }
                }
                else if (e["__should_not_have_thrown"] != DynamicValue.Nil)
                {
                    CallsAnyAsserts = true;

                    if (e["__threw"] == false)
                    {
                        Successful = true;
                    }
                    else
                    {
                        ErrorMessage = "Expected function to be successful, but it threw.";
                    }
                }
            }
        }
        else
        {
            ErrorMessage = exception.Message;
        }

        if (!Successful)
        {
            Exception = exception;
            foreach (var (id, runningFiber) in fiber.VirtualMachine.Scheduler.Fibers.Entries)
            {
                var list = new List<string>();
                list.AddRange(runningFiber.StackTrace(false).Split('\n').Where(x => !string.IsNullOrEmpty(x)));
                
                FiberStackTraces[id] = list;
            }
        }
        
        _processingCrash = false;
    }

    private void OnNativeFunctionInvoke(Fiber fiber, NativeFunctionDelegate nativeFunction)
    {
        var nativeFunctionType = nativeFunction.Method.DeclaringType;
        if (nativeFunctionType == null) return;

        if (nativeFunctionType.IsAssignableTo(typeof(AssertModule)))
        {
            CallsAnyAsserts = true;
        }
    }
}