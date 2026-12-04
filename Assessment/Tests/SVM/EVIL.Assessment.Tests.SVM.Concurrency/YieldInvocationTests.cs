namespace EVIL.Assessment.Tests.SVM.Concurrency;

using EVIL.Assessment.Tests.Base;
using EVIL.VM.VIK.TypeSystem;

[TestFixture]
public class YieldInvocationTests : EvilTest
{
    [Test]
    public void Yield_WithSimpleFunctionCall_ReturnsCallResult()
    {
        var script = """
            fn worker(x) {
                ret x * 2;
            }

            fn test() {
                val res = yield worker(21);
                ret res;
            }
            """;

        var result = EvilTestResult(script);
        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
        Assert.That(result.Number, Is.EqualTo(42.0));
    }

    [Test]
    public void Yield_WithMethodInvocation_ReturnsCallResult()
    {
        var script = """
            fn test() {
                val worker = {
                    multiplier: 3,
                    compute: self::fn(a, b) {
                        ret (a + b) * self.multiplier;
                    }
                };
                val res = yield worker:compute(4, 6);
                ret res;
            }
            """;

        var result = EvilTestResult(script);
        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
        Assert.That(result.Number, Is.EqualTo(30.0));
    }

    [Test]
    public void Yield_WithTableMemberInvocation_ReturnsCallResult()
    {
        var script = """
            fn test() {
                val service = {
                    action: fn(x) -> x + 100
                };
                val res = yield service.action(23);
                ret res;
            }
            """;

        var result = EvilTestResult(script);
        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
        Assert.That(result.Number, Is.EqualTo(123.0));
    }

    [Test]
    public void Yield_WithArrayIndexerInvocation_ReturnsEachCallResult()
    {
        var script = """
            fn test() {
                val funcs = [
                    fn(x) -> x + 1,
                    fn(x) -> x * 10
                ];
                val res0 = yield funcs[0](5);
                val res1 = yield funcs[1](5);
                ret [res0, res1];
            }
            """;

        var result = EvilTestResult(script);
        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Array));
        Assert.That(result.Array![0].Number, Is.EqualTo(6.0));
        Assert.That(result.Array![1].Number, Is.EqualTo(50.0));
    }

    [Test]
    public void Yield_WithReturnedFunctionInvocation_ReturnsCallResult()
    {
        var script = """
            fn get_worker() {
                ret fn(a, b) -> a + b;
            }

            fn test() {
                val res = yield get_worker()(20, 22);
                ret res;
            }
            """;

        var result = EvilTestResult(script);
        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
        Assert.That(result.Number, Is.EqualTo(42.0));
    }

    [Test]
    public void Yield_WithParenthesizedConditionalInvocation_ReturnsSelectedCallResults()
    {
        var script = """
            fn add1(x) -> x + 1;
            fn add2(x) -> x + 2;

            fn test() {
                val r1 = yield (true ? add1 : add2)(10);
                val r2 = yield (false ? add1 : add2)(10);
                ret [r1, r2];
            }
            """;

        var result = EvilTestResult(script);
        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Array));
        Assert.That(result.Array![0].Number, Is.EqualTo(11.0));
        Assert.That(result.Array![1].Number, Is.EqualTo(12.0));
    }
}