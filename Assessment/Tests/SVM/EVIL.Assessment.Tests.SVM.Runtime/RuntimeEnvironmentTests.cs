namespace EVIL.Assessment.Tests.SVM.Runtime;

using System;
using System.IO;
using System.Threading.Tasks;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.Runtime;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;
using Array = EVIL.VM.VIK.Collections.Array;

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
    public void EvilRuntime_DoesNotRegisterLegacyImportGlobals()
    {
        _evilRuntime.RegisterBuiltInModules();

        Assert.That(_vm.Global["dofile"].Type, Is.EqualTo(DynamicValueType.Nil));
        Assert.That(_vm.Global["require"].Type, Is.EqualTo(DynamicValueType.Nil));
        Assert.That(_vm.ScriptModuleResolver, Is.Not.Null);
    }

    [Test]
    public async Task Use_ResolvesModuleAndPathFromImportPaths()
    {
        var root = Path.Combine(
            TestContext.CurrentContext.WorkDirectory,
            $"script_import_{Guid.NewGuid():N}"
        );
        var importPath = Path.Combine(root, "search");
        var requesterPath = Path.Combine(root, "requester", "main.vil");
        try
        {
            Directory.CreateDirectory(Path.Combine(importPath, "external"));
            Directory.CreateDirectory(Path.GetDirectoryName(requesterPath)!);

            File.WriteAllText(
                Path.Combine(importPath, "external", "module.vil"),
                "ret { answer: 42 };"
            );
            File.WriteAllText(
                Path.Combine(importPath, "direct.vil"),
                "ret { answer: 58 };"
            );

            var importPaths = new Array(1)
            {
                [0] = importPath
            };
            _vm.Global["__IMPORT_PATHS"] = importPaths;

            _vm.MainFiber.Schedule(
                new Compiler().Compile(
                    "use \"external.module\" as module; " +
                    "use \"./direct.vil\" as direct; " +
                    "result = module.answer + direct.answer;",
                    requesterPath
                )
            );
            await _vm.MainFiber.BlockUntilFinishedAsync().WaitAsync(TimeSpan.FromSeconds(5));

            Assert.That(_vm.Global["result"].Number, Is.EqualTo(100));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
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