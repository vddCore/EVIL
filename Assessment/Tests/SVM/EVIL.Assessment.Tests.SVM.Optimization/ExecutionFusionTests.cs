namespace EVIL.Assessment.Tests.SVM.Optimization;

using EVIL.Assessment.Tests.Base;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;

[TestFixture]
public class ExecutionFusionTests : EvilTest
{
    [Test]
    public void FusedLocalLoadAndOne_PreservesResultsWhenQuantumIsOne()
    {
        VM.MainFiber.ProcessingBatchQuantum = 1;

        var result = EvilTestResult("""
            fn test() {
                rw val a = 2;
                rw val b = 3;
                ret a + 1 + b + 1;
            }
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(7.0));
        }
    }

    [Test]
    public void UnfusedLocalLoadAndOne_PreservesTheSameResult()
    {
        VM.MainFiber.EnableExecutionPlanFusion = false;

        var result = EvilTestResult("""
            fn test() {
                rw val a = 2;
                rw val b = 3;
                ret a + 1 + b + 1;
            }
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(7.0));
        }
    }

    [TestCase(true, 128)]
    [TestCase(true, 1)]
    [TestCase(false, 128)]
    public void EachHeader_PreservesLoopBehavior(bool enableFusion, int quantum)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;
        VM.MainFiber.ProcessingBatchQuantum = (ushort)quantum;

        var result = EvilTestResult("""
            fn find() {
                val values = { 4, 5 };
                each (rw val key, value : values) {
                    ret value;
                }
                ret 0;
            }
            fn test() {
                val empty = {};
                val single = { 7 };
                val values = { 10, 20, 30 };
                val pairs = { first: 2, second: 3 };
                rw val total = 0;
                each (rw val value : empty) {
                    total += 100;
                }
                each (rw val value : single) {
                    total += value;
                }
                each (rw val value : values) {
                    if (value == 20) {
                        skip;
                    }
                    total += value;
                }
                each (rw val key, value : pairs) {
                    if (key == "first") {
                        total += value * 10;
                    } else {
                        total += value;
                    }
                }
                each (rw val value : values) {
                    total += value;
                    break;
                }
                ret total + find();
            }
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(84.0));
        }
    }

    [TestCase(true, 128)]
    [TestCase(true, 1)]
    [TestCase(false, 1)]
    public void ArgumentLoadOne_PreservesResults(bool enableFusion, int quantum)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;
        VM.MainFiber.ProcessingBatchQuantum = (ushort)quantum;

        var result = EvilTestResult("""
            fn test(value) -> value + 1;
            """, 41);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(42.0));
        }
    }

    [TestCase(true, 128)]
    [TestCase(true, 1)]
    [TestCase(false, 1)]
    public void ClosureLoadOne_PreservesResults(bool enableFusion, int quantum)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;
        VM.MainFiber.ProcessingBatchQuantum = (ushort)quantum;

        var result = EvilTestResult("""
            fn test() {
                val captured = 41;
                val inner = fn() -> captured + 1;
                ret inner();
            }
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(42.0));
        }
    }
}