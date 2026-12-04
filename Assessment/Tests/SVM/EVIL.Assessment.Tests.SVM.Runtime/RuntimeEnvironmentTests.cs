namespace EVIL.Assessment.Tests.SVM.Runtime;

using System;
using System.Threading.Tasks;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.Runtime;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;

public class RuntimeEnvironmentTests
{
    private VirtualMachine _vm;
    private EvilRuntime _evilRuntime;

    [SetUp]
    public void Setup()
    {
        _vm = new VirtualMachine();
        _evilRuntime = new EvilRuntime(_vm);
        _vm.Run();
    }

    [TearDown]
    public void Teardown()
    {
        _vm.Stop();
        _evilRuntime = null!;
    }

    [Test]
    public async Task RegisterBuiltInFunctions_WithRuntime_RegistersRequiredGlobals()
    {
        _evilRuntime.RegisterBuiltInModules();
        _evilRuntime.RegisterBuiltInFunctions();

        await _vm.MainFiber.BlockUntilFinishedAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(_vm.Global["dofile"].Type, Is.Not.EqualTo(DynamicValueType.Nil));
        Assert.That(_vm.Global["require"].Type, Is.Not.EqualTo(DynamicValueType.Nil));
    }

    [Test]
    public void Register_WithNumber_StoresGlobalValue()
    {
        var value = _evilRuntime.Register("testvalue", 21.37);

        Assert.That(
            _vm.Global["testvalue"],
            Is.EqualTo(value)
        );
    }


    [Test]
    public void Register_WithString_StoresGlobalValue()
    {
        var value = _evilRuntime.Register("testvalue", "blah");

        Assert.That(
            _vm.Global["testvalue"],
            Is.EqualTo(value)
        );
    }

    [Test]
    public void Register_WithBoolean_StoresGlobalValue()
    {
        var value = _evilRuntime.Register("testvalue", true);

        Assert.That(
            _vm.Global["testvalue"],
            Is.EqualTo(value)
        );
    }

    [Test]
    public void Register_WithTable_StoresGlobalValue()
    {
        var t = new Table();
            
        var value = _evilRuntime.Register("testvalue", t);

        Assert.That(
            _vm.Global["testvalue"],
            Is.EqualTo(value)
        );
    }

    [Test]
    public void Register_WithQualifiedName_StoresValueInNestedGlobal()
    {
        var value = _evilRuntime.Register("__rt.values.TEST_VALUE", 21.37);

        Assert.That(
            _vm.Global["__rt"].Table!["values"].Table!["TEST_VALUE"],
            Is.EqualTo(value)
        );
    }
}