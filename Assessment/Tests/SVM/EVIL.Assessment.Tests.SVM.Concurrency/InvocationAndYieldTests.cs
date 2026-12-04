namespace EVIL.Assessment.Tests.SVM.Concurrency;

using EVIL.Assessment.Tests.Base;
using EVIL.VM.VIK.TypeSystem;

[TestFixture]
public class MethodInvocationTests : EvilTest
{
    [Test]
    public void Invoke_WithMethodCall_UsesImplicitSelf()
    {
        var script = """
            fn test() {
                val counter = {
                    count: 10,
                    add: self::fn(n) {
                        self.count += n;
                        ret self.count;
                    }
                };
                ret counter:add(5);
            }
            """;

        var result = EvilTestResult(script);
        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
        Assert.That(result.Number, Is.EqualTo(15.0));
    }

    [Test]
    public void Invoke_WithChainedMethodCalls_ExecutesCorrectly()
    {
        var script = """
            fn test() {
                val builder = {
                    value: 1,
                    double_it: self::fn() {
                        self.value *= 2;
                        ret self;
                    },
                    add: self::fn(n) {
                        self.value += n;
                        ret self;
                    },
                    get: self::fn() -> self.value
                };
                ret builder:double_it():add(10):get();
            }
            """;

        var result = EvilTestResult(script);
        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
        Assert.That(result.Number, Is.EqualTo(12.0));
    }

    [Test]
    public void Invoke_WithTernaryMethodCall_ExecutesSelectedCall()
    {
        var script = """
            fn test() {
                val obj = {
                    greet: self::fn() -> "hello from obj"
                };
                val r1 = true ? obj:greet() : "fallback";
                val r2 = false ? obj:greet() : "fallback";
                ret [r1, r2];
            }
            """;

        var result = EvilTestResult(script);
        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Array));
        Assert.That(result.Array![0].String, Is.EqualTo("hello from obj"));
        Assert.That(result.Array![1].String, Is.EqualTo("fallback"));
    }

}
