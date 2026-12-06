namespace EVIL.Assessment.Tests.SVM.Optimization;

using System;
using EVIL.Assessment.Tests.Base;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;

[TestFixture]
public class ExecutionFusionTests : EvilTest
{
    [TestCase(true, 128, 0)]
    [TestCase(true, 128, 4)]
    [TestCase(true, 2, 4)]
    [TestCase(true, 1, 4)]
    [TestCase(false, 128, 0)]
    [TestCase(false, 128, 4)]
    public void LessThanBranch_PreservesLoopResults(bool enableFusion, int quantum, int limit)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;
        VM.MainFiber.ProcessingBatchQuantum = (ushort)quantum;

        var result = EvilTestResult($$"""
            fn test() {
                rw val i = 0;
                val limit = {{limit}};
                while (i < limit) {
                    i++;
                }
                ret i;
            }
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo((double)limit));
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void LessThanBranch_PreservesMetamethodContinuation(bool enableFusion)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;

        var metamethodChunk = Compiler.Compile(
            "fn lessThan(left, right) -> false;",
            "less_than_branch_metamethod"
        );
        var metaTable = new Table();
        metaTable.Set(
            Table.LessThanMetaKeyVal,
            DynamicValue.FromExtension(metamethodChunk["lessThan"]!)
        );
        VM.Global.Set("left", new Table { MetaTable = metaTable });
        VM.Global.Set("right", new Table());

        var result = EvilTestResult("""
            fn test() {
                rw val count = 0;
                while (left < right) {
                    count++;
                }
                ret count;
            }
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(0.0));
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void LessThanBranch_PreservesComparisonErrors(bool enableFusion)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;

        var exception = Assert.Throws<Exception>(() => EvilTestResult("""
            fn test() {
                while ("left" < 1) {}
                ret 0;
            }
            """));

        Assert.That(exception!.InnerException, Is.Not.Null);
    }

    [TestCase(true, 128)]
    [TestCase(true, 3)]
    [TestCase(true, 2)]
    [TestCase(true, 1)]
    [TestCase(false, 128)]
    public void LocalIncrement_PreservesResults(bool enableFusion, int quantum)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;
        VM.MainFiber.ProcessingBatchQuantum = (ushort)quantum;

        var result = EvilTestResult("""
            fn test() {
                rw val value = 41;
                value++;
                ret value;
            }
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(42.0));
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void LocalIncrement_PreservesMetamethodDispatch(bool enableFusion)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;

        var metamethodChunk = Compiler.Compile(
            "fn increment(value) -> 42;",
            "local_increment_metamethod"
        );
        var metaTable = new Table();
        metaTable.Set(
            Table.IncrementMetaKeyVal,
            DynamicValue.FromExtension(metamethodChunk["increment"]!)
        );
        VM.Global.Set("target", new Table { MetaTable = metaTable });

        var result = EvilTestResult("""
            fn test() {
                rw val value = target;
                value++;
                ret value;
            }
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(42.0));
        }
    }

    [TestCase(true, 128)]
    [TestCase(true, 4)]
    [TestCase(true, 3)]
    [TestCase(true, 1)]
    [TestCase(false, 128)]
    public void LocalAddOne_PreservesAssignmentResults(bool enableFusion, int quantum)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;
        VM.MainFiber.ProcessingBatchQuantum = (ushort)quantum;

        var result = EvilTestResult("""
            fn test() {
                rw val value = 41;
                value += 1;
                ret value;
            }
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(42.0));
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void LocalAddOne_PreservesDynamicStringAddition(bool enableFusion)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;

        var result = EvilTestResult("""
            fn test() {
                rw val value = "value";
                value += 1;
                ret value;
            }
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.String));
            Assert.That(result.String, Is.EqualTo("value1"));
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void LocalAddOne_PreservesMetamethodDispatch(bool enableFusion)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;

        var metamethodChunk = Compiler.Compile(
            "fn add(left, right) -> 42;",
            "local_add_one_metamethod"
        );
        var metaTable = new Table();
        metaTable.Set(
            Table.AddMetaKeyVal,
            DynamicValue.FromExtension(metamethodChunk["add"]!)
        );
        VM.Global.Set("target", new Table { MetaTable = metaTable });

        var result = EvilTestResult("""
            fn test() {
                rw val value = target;
                value += 1;
                ret value;
            }
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(42.0));
        }
    }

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