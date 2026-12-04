namespace EVIL.Assessment.Tests.SVM.Debugger;

using EVIL.Assessment.Tests.Base;
using EVIL.SVM.Runtime;
using EVIL.SVM.Runtime.Modules;
using EVIL.VM.VIK.Collections;
using NUnit.Framework;
using Shouldly;

public class DebugModuleTests : EvilTest
{
    private EvilRuntime _evilRuntime = null!;

    protected override void OnBeforeVirtualMachineInitialized()
    {
        _evilRuntime = new EvilRuntime(VM);
        _evilRuntime.RegisterModule<DebugModule>(out _);
    }

    public override void Teardown()
    {
        base.Teardown();
        _evilRuntime = null!;
    }

    [Test]
    public void StackTrace_WithCurrentFunctionAndArguments_ReturnsFrameMetadata()
    {
        var t = EvilTestResult(
            "fn test(a = 1, b = 2, c = 3) -> debug.strace(true);"
        ).Array!;
        var frame = (Table)t[0];

        frame["is_script"].ShouldBe(true);
        frame["fn_name"].ShouldBe("test");
        frame["def_on_line"].ShouldBe(1);

        var args = (Table)frame["args"];
        args[0].ShouldBe(1);
        args[1].ShouldBe(2);
        args[2].ShouldBe(3);
    }

    [Test]
    public void StackTraceString_WithNestedCalls_IncludesSourceFramesAndLineNumbers()
    {
        var s = (string)EvilTestResult(
            "fn nested_2() {\n" +
            "   ret debug.strace_s();\n" +
            "}\n" +
            "" +
            "fn nested_1() {\n" +
            "   ret nested_2();\n" +
            "}\n" +
            "" +
            "fn nested_0() {\n" +
            "   ret nested_1();\n" +
            "}\n" +
            "" +
            "fn test() {\n" +
            "   val test = 20;\n" +
            "   val test2 = 21;\n" +
            "\n" +
            "   ret nested_0();\n" +
            "}\n"
        );

        s.ShouldContain(
            "at clr!EVIL.SVM.Runtime.Modules.DebugModule::StackTraceString",
            Case.Sensitive
        );

        s.ShouldContain(
            "at nested_2 in !module_test_file!: line 2",
            Case.Sensitive
        );

        s.ShouldContain(
            "at nested_1 in !module_test_file!: line 5",
            Case.Sensitive
        );

        s.ShouldContain(
            "at nested_0 in !module_test_file!: line 8",
            Case.Sensitive
        );

        s.ShouldContain(
            "at test in !module_test_file!: line 14",
            Case.Sensitive
        );
    }
}
