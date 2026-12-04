namespace EVIL.Assessment.Tests.SVM.Runtime.ModuleTests;

using System;
using EVIL.SVM.Runtime;
using EVIL.SVM.Runtime.Modules;
using NUnit.Framework;
using Shouldly;

public class CoreModuleTest : ModuleTest<CoreModule>
{
    [Test]
    public void Fail_WhenCalled_ThrowsUserFailException()
    {
        var e = Should.Throw<Exception>(() => EvilTestResult("(fn -> core.fail(':( your computer ran'))();"));
        e.InnerException.ShouldBeOfType<UserFailException>();
        ((UserFailException)e.InnerException).Message.ShouldBe(":( your computer ran");
    }
}