namespace EVIL.Assessment.Tests.SVM;

using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;
using EVIL.SVM.ExecutionEngine.TypeSystem;
using EVIL.SVM.Runtime;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;
using Shouldly;

[TestFixture]
public class TypedErrorTests
{
    [Test]
    public void TypedError_IndexExposesReadOnlyIdentifierWithoutReplacingUserData()
    {
        var userData = new Table { { "type", "user-data" } };
        var error = new Error(userData, null, "NetworkFailure");
        var value = new DynamicValue(error);
        var typeKey = new DynamicValue("type");

        error.TypeIdentifier.ShouldBe("NetworkFailure");
        value.Index(typeKey).String.ShouldBe("NetworkFailure");
        error.Contains(typeKey).ShouldBeTrue();
        userData[typeKey].String.ShouldBe("user-data");

        Should.Throw<RecoverableVirtualMachineException>(
            () => value.SetEntry(typeKey, new DynamicValue("changed"))
        );

        userData[typeKey].String.ShouldBe("user-data");
    }

    [Test]
    public void UntypedError_IndexAndAssignmentPreserveUserDataBehavior()
    {
        var userData = new Table { { "type", "user-data" } };
        var error = new Error(userData);
        var value = new DynamicValue(error);
        var typeKey = new DynamicValue("type");

        error.TypeIdentifier.ShouldBeNull();
        value.Index(typeKey).String.ShouldBe("user-data");

        value.SetEntry(typeKey, new DynamicValue("updated"));

        userData[typeKey].String.ShouldBe("updated");
    }

    [TestCase("error<NetworkFailure>", false)]
    [TestCase("error<NetworkFailure>(\"service unavailable\") { type: \"user-data\" }", true)]
    public async Task CompilerAndErrNew_PreserveTypedErrorIdentifier(
        string expression,
        bool hasUserDataType)
    {
        var vm = new VirtualMachine();
        new EvilRuntime(vm).RegisterBuiltInModules();

        var chunk = new Compiler().Compile(
            $"typed_error = {expression};",
            "typed_error.vil"
        );

        vm.MainFiber.Schedule(chunk);
        vm.Run();
        await vm.MainFiber.BlockUntilFinishedAsync();
        vm.Stop();

        var error = vm.Global["typed_error"].GetExtensionValue<Error>()!;
        error.TypeIdentifier.ShouldBe("NetworkFailure");
        error[new DynamicValue("type")].String.ShouldBe("NetworkFailure");
        error.Contains(new DynamicValue("type")).ShouldBe(hasUserDataType);
    }
}