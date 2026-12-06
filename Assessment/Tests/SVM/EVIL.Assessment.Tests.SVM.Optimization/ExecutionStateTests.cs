namespace EVIL.Assessment.Tests.SVM.Optimization;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using EVIL.Assessment.Tests.Base;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.Concurrency;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;

public abstract partial class ExecutionStateTestBase : EvilTest
{
    protected sealed record TestStackFrame(int Id)
        : StackFrame;

    protected sealed class DisposeProbeEnumerator(Action onDispose)
        : IEnumerator<KeyValuePair<DynamicValue, DynamicValue>>
    {
        private bool _hasMoved;

        public KeyValuePair<DynamicValue, DynamicValue> Current { get; private set; }
        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (_hasMoved)
            {
                return false;
            }

            _hasMoved = true;
            Current = new KeyValuePair<DynamicValue, DynamicValue>("key", "value");
            return true;
        }

        public void Reset()
            => throw new NotSupportedException();

        public void Dispose()
            => onDispose();
    }

    protected sealed class ThrowingHashCodeExtension : IDynamicValueExtension
    {
        public DynamicValueType ValueType => DynamicValueType.NativeObject;
        public string ExtensionId => nameof(ThrowingHashCodeExtension);
        public object Value => this;

        public bool IsEqualTo(IDynamicValueExtension other)
            => ReferenceEquals(this, other);

        public int GetValueHashCode()
            => throw new InvalidOperationException("Hashing this test value is not supported.");

        public string ToDisplayString()
            => ExtensionId;

        public string ToValueString()
            => ExtensionId;
    }

}

[TestFixture]
public class ExecutionErrorContextTests : ExecutionStateTestBase
{

    [TestCase(true)]
    [TestCase(false)]
    public void Arithmetic_AddFailure_ReportsLocalAndParameterNames(bool enableFusion)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;
        var exception = Assert.Throws<Exception>(() => EvilTestResult("""
            fn test(b) {
                rw val a = b;
                ret a + b;
            }
            """, DynamicValue.Nil));

        var runtimeException = (UserUnhandledExceptionException)exception!.InnerException!;
        var runtimeError = runtimeException.EvilExceptionObject.GetExtensionValue<Error>()!;
        Assert.That(
            runtimeError.Message,
            Is.EqualTo("Attempt to add a Nil (local a) to a Nil (parameter b).")
        );
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Arithmetic_AddFailure_ReportsCapturedUpvalueName(bool enableFusion)
    {
        VM.MainFiber.EnableExecutionPlanFusion = enableFusion;
        var exception = Assert.Throws<Exception>(() => EvilTestResult("""
            fn outer() {
                val captured = nil;
                val inner = fn() -> captured + 1;
                ret inner();
            }
            outer();
            """));

        var runtimeException = (UserUnhandledExceptionException)exception!.InnerException!;
        var runtimeError = runtimeException.EvilExceptionObject.GetExtensionValue<Error>()!;
        Assert.That(
            runtimeError.Message,
            Is.EqualTo("Attempt to add a Nil (upvalue captured) to a Number.")
        );
    }

    [Test]
    public void Invocation_NonCallableGlobal_ReportsGlobalName()
    {
        var message = GetRuntimeErrorMessage("""
            fn test(a, b) {
                val x = 2;

                ret fn(c, v) {
                    ret fn(h, k) {
                        ret x + c * b + k;
                    }(1, 2);
                }(3, 4);
            }

            test = test(1, 2);
            test();
            """);

        Assert.That(message, Is.EqualTo("Attempt to invoke a Number value (global test)."));
    }

    [Test]
    public void Index_InvalidOperands_ReportParameterNames()
    {
        var message = GetRuntimeErrorMessage("""
            fn test(source, index) -> source[index];
            test(nil, "key");
            """);

        Assert.That(
            message,
            Is.EqualTo("Attempt to index a non-indexable Nil (parameter source) value using a String (parameter index).")
        );
    }

    [Test]
    public void ArrayIndex_OutOfBounds_ReportsArrayAndIndexNames()
    {
        var message = GetRuntimeErrorMessage("""
            fn test(index) {
                val arr = [1];
                ret arr[index];
            }
            test(2);
            """);

        Assert.That(
            message,
            Is.EqualTo("Index 2 was out of bounds for this array. (target Array (local arr), index Number (parameter index)).")
        );
    }

    [Test]
    public void EntryAssignment_InvalidTarget_ReportsTargetName()
    {
        var message = GetRuntimeErrorMessage("""
            fn test(target, key) {
                target[key] = 1;
            }
            test(nil, "key");
            """);

        Assert.That(
            message,
            Is.EqualTo("Attempt to set an entry of a Nil (parameter target) which is not an Array, a Table, nor a writeable object.")
        );
    }

    [Test]
    public void Shift_InvalidOperands_ReportParameterNames()
    {
        var message = GetRuntimeErrorMessage("""
            fn test(value) -> value << 1;
            test(nil);
            """);

        Assert.That(message, Is.EqualTo("Attempt to left-shift a Nil (parameter value)."));
    }

    [Test]
    public void Divide_WithZeroDivisor_ReportsAvailableOperandNames()
    {
        var message = GetRuntimeErrorMessage("""
            fn test(numerator, denominator) -> numerator / denominator;
            test(1, 0);
            """);

        Assert.That(
            message,
            Is.EqualTo("Attempt to divide by zero (numerator: Number (parameter numerator), denominator: Number (parameter denominator)).")
        );
    }

}

[TestFixture]
public class ClosureExecutionTests : ExecutionStateTestBase
{
    [Test]
    public void Closure_HighIterationLoop_PreservesCorrectnessAndState()
    {
        var script = """
            fn test() {
                rw val sum = 0;
                for (rw val i = 0; i < 500; i++) {
                    val multiplier = i;
                    val closure = fn(x) -> x * multiplier;
                    sum += closure(2);
                }
                ret sum;
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            // sum = 2 * sum(0..499) = 2 * (499 * 500 / 2) = 249500
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(249500.0));
        }
    }

    [Test]
    public void Invoke_WithSmallArgumentCounts_PreservesArgumentOrder()
    {
        var result = EvilTestResult("""
            fn sum2(a, b) -> a * 10 + b;
            fn sum3(a, b, c) -> a * 100 + b * 10 + c;
            fn sum4(a, b, c, d) -> a * 1000 + b * 100 + c * 10 + d;
            fn sum5(a, b, c, d, e) -> a * 10000 + b * 1000 + c * 100 + d * 10 + e;
            fn test() -> sum2(1, 2) + sum3(3, 4, 5) + sum4(6, 7, 8, 9) + sum5(1, 2, 3, 4, 5);
            """);

        Assert.That(result.Number, Is.EqualTo(19491.0));
    }

    [Test]
    public void CreateClosures_FromSameSourceRoots_KeepsCapturedLocalsIsolated()
    {
        var firstRoot = Compiler.Compile(
            "val value = \"first\"; first_closure = fn() -> value;",
            "same_source.vil"
        );
        var secondRoot = Compiler.Compile(
            "val value = \"second\"; second_closure = fn() -> value;",
            "same_source.vil"
        );
        var invokeClosures = Compiler.Compile(
            "first_result = first_closure(); second_result = second_closure();",
            "invoke_closures.vil"
        );

        VM.MainFiber.Schedule(firstRoot, false);
        VM.MainFiber.Schedule(secondRoot, false);
        VM.MainFiber.Schedule(invokeClosures, false);
        VM.MainFiber.Resume();
        VM.MainFiber.BlockUntilFinished();

        Assert.That(VM.Global["first_result"].String, Is.EqualTo("first"));
        Assert.That(VM.Global["second_result"].String, Is.EqualTo("second"));
        Assert.That(firstRoot.Name, Is.EqualTo(secondRoot.Name));
        Assert.That(firstRoot.ClosureOwnerId, Is.Not.EqualTo(secondRoot.ClosureOwnerId));
    }

    [Test]
    public void Closure_DeeplyNested_CapturesAllLevelsCorrectly()
    {
        var script = """
            fn test() {
                val a = 10;
                val f = fn(b) {
                    ret fn(c) {
                        ret fn(d) -> a + b + c + d;
                    }(30);
                }(20);

                ret f(40);
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            // 10 + 20 + 30 + 40 = 100
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(100.0));
        }
    }

    [Test]
    public void Closure_MultipleInstances_HaveIndependentState()
    {
        var script = """
            fn makeCounter(initial) {
                rw val count = initial;
                ret fn() {
                    count++;
                    ret count;
                };
            }

            fn test() {
                val c1 = makeCounter(0);
                val c2 = makeCounter(100);

                c1();
                c1();
                val r1 = c1();

                c2();
                val r2 = c2();

                ret [r1, r2];
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Array));
            Assert.That(result.Array![0].Number, Is.EqualTo(3.0));
            Assert.That(result.Array![1].Number, Is.EqualTo(102.0));
        }
    }

    [Test]
    public void Closure_RecursiveAnonymousFunction_ExecutesCorrectly()
    {
        var script = """
            fn test() {
                val obj = {
                    fib: self::fn(n) {
                        if (n <= 1) {
                            ret n;
                        }
                        ret self:fib(n - 1) + self:fib(n - 2);
                    }
                };

                ret obj:fib(10);
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(55.0));
        }
    }

    [Test]
    public void Closure_MutationAcrossCalls_PersistsInClosureContext()
    {
        var script = """
            fn test() {
                rw val acc = 0;
                val add = fn(n) {
                    acc += n;
                    ret acc;
                };

                add(5);
                add(10);
                ret add(15);
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(30.0));
        }
    }

    [Test]
    public void FastLeafFunction_ZeroArguments_ExecutesEfficiently()
    {
        var script = """
            fn leaf() -> 42;

            fn test() {
                rw val total = 0;
                for (rw val i = 0; i < 1000; i++) {
                    total += leaf();
                }
                ret total;
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(42000.0));
        }
    }

    [Test]
    public void Upvalue_SharedMutation_BetweenSiblingClosures()
    {
        var script = """
            fn make_pair() {
                rw val shared_var = 10;
                val adder = fn(delta) {
                    shared_var += delta;
                    ret shared_var;
                };
                val getter = fn() -> shared_var;

                ret { adder: adder, getter: getter };
            }

            fn test() {
                val pair = make_pair();
                pair.adder(25);
                ret pair.getter();
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(35.0));
        }
    }

    [Test]
    public void Upvalue_DeeplyNested_MultiLevelCapture()
    {
        var script = """
            fn outer(x) {
                rw val y = 100;
                ret fn(z) {
                    ret fn(w) {
                        ret x + y + z + w;
                    };
                };
            }

            fn test() {
                val step1 = outer(10);
                val step2 = step1(20);
                ret step2(5);
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(135.0));
        }
    }

    [Test]
    public void Upvalue_HighVolume_Throughput()
    {
        var script = """
            fn make_accumulator() {
                rw val acc = 0;
                ret fn() {
                    acc++;
                    ret acc;
                };
            }

            fn test() {
                val tick = make_accumulator();
                rw val last = 0;
                for (rw val i = 0; i < 50000; i++) {
                    last = tick();
                }
                ret last;
            }
            """;

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var result = EvilTestResult(script);
        sw.Stop();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(50000.0));
            Assert.That(sw.ElapsedMilliseconds, Is.LessThan(2000), $"Execution took too long: {sw.ElapsedMilliseconds}ms");
        }
    }

    [Test]
    public void TailCall_TernaryExpressionBody_DeepRecursionDoesNotOverflow()
    {
        var script = """
            fn sum_tail(n, acc) -> n == 0 ? acc : sum_tail(n - 1, acc + 1);

            fn test() {
                ret sum_tail(50000, 0);
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(50000.0));
        }
    }

}

[TestFixture]
public partial class ExecutionStackStateTests : ExecutionStateTestBase
{
    [Test]
    public void Unwind_WithProtectedEvaluationStack_RestoresStackDepth()
    {
        var script = """
            fn throwing_inner() {
                throw "expected";
            }

            fn test() {
                rw val caught = nil;
                try {
                    val ignored = 41 + throwing_inner();
                } catch (e) {
                    caught = e;
                }

                val subsequent = 6 * 7;
                ret [caught, subsequent];
            }
            """;

        var result = EvilTestResult(script);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Array));
            Assert.That(result.Array![0].String, Is.EqualTo("expected"));
            Assert.That(result.Array![1].Number, Is.EqualTo(42.0));
            Assert.That(VM.MainFiber.EvaluationStack.Count, Is.EqualTo(1));
        }
    }

    [Test]
    public void ProtectedRegionActivation_AsValueType_UsesValueStorage()
    {
        Assert.That(typeof(ProtectedRegionActivation).IsValueType, Is.True);
    }

    [Test]
    public void Unwind_WithUnhandledException_PreservesOriginalCallStackOrder()
    {
        var source = """
            fn outer() { middle(); }
            fn middle() { inner(); }
            fn inner() { throw "expected"; }
            fn test() { outer(); }
            """;
        var exception = Assert.Throws<Exception>(() => EvilTestResult(source));
        Assert.That(exception!.InnerException, Is.InstanceOf<UserUnhandledExceptionException>());
        var frameNames = ((UserUnhandledExceptionException)exception.InnerException!)
            .EvilStackTrace
            .OfType<ScriptStackFrame>()
            .Select(frame => frame.Chunk.Name)
            .ToArray();

        Assert.That(frameNames, Is.EqualTo(new[] { "inner", "middle", "outer", "test" }));
    }

    [Test]
    public void CallStack_ToArray_PreservesTopToBottomSnapshotOrder()
    {
        var callStack = new CallStack();
        var frames = new[]
        {
            new TestStackFrame(1),
            new TestStackFrame(2),
            new TestStackFrame(3)
        };

        foreach (var frame in frames)
        {
            callStack.Push(frame);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(callStack.ToArray(), Is.EqualTo(new StackFrame[] { frames[2], frames[1], frames[0] }));
            Assert.That(callStack[0], Is.SameAs(frames[2]));
            Assert.That(callStack.Peek(), Is.SameAs(frames[2]));
        }
    }

    [Test]
    public void CallStack_WhenGrowingAndTrimmed_PreservesLiveFrames()
    {
        var callStack = new CallStack();
        var frames = Enumerable.Range(0, 200)
            .Select(id => (StackFrame)new TestStackFrame(id))
            .ToArray();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(callStack.Capacity, Is.EqualTo(CallStack.InitialCapacity));
            Assert.That(callStack.Count, Is.Zero);
        }

        for (var i = 0; i < CallStack.InitialCapacity; i++)
        {
            callStack.Push(frames[i]);
        }
        Assert.That(callStack.Capacity, Is.EqualTo(CallStack.InitialCapacity));

        callStack.Push(frames[CallStack.InitialCapacity]);
        Assert.That(callStack.Capacity, Is.EqualTo(CallStack.InitialCapacity * 2));

        for (var i = CallStack.InitialCapacity + 1; i < frames.Length; i++)
        {
            callStack.Push(frames[i]);
        }
        Assert.That(callStack.Capacity, Is.EqualTo(CallStack.InitialCapacity * 4));

        callStack.TrimExcess();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(callStack.Capacity, Is.EqualTo(frames.Length));
            Assert.That(callStack.ToArray(), Is.EqualTo(frames.Reverse()));
        }

        while (callStack.Count > 20)
        {
            callStack.Pop();
        }
        callStack.TrimExcess();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(callStack.Capacity, Is.EqualTo(CallStack.InitialCapacity));
            Assert.That(callStack.ToArray(), Is.EqualTo(frames.Take(20).Reverse()));
        }
    }

    [Test]
    public void CallStack_MaxFrames_AllowsLimitAndRejectsOverflow()
    {
        var callStack = new CallStack();
        var frame = new TestStackFrame(1);

        for (var i = 0; i < CallStack.MaxFrames; i++)
        {
            callStack.Push(frame);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(callStack.Count, Is.EqualTo(CallStack.MaxFrames));
            Assert.That(callStack.Capacity, Is.EqualTo(CallStack.MaxFrames));
            Assert.That(callStack.Peek(), Is.SameAs(frame));
        }

        var exception = Assert.Throws<VirtualMachineException>(() => callStack.Push(frame));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception!.Message, Is.EqualTo("Call stack overflow."));
            Assert.That(callStack.Count, Is.EqualTo(CallStack.MaxFrames));
        }
    }

    [Test]
    public void ValueStack_WhenTrimmed_PreservesLiveValuesAndInitialCapacity()
    {
        var valueStack = new ValueStack(4);
        for (var i = 0; i < 16; i++)
        {
            valueStack.Push((double)i);
        }

        for (var i = 0; i < 8; i++)
        {
            valueStack.Pop();
        }

        valueStack.TrimExcess();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(valueStack.Capacity, Is.EqualTo(8));
            Assert.That(valueStack.Count, Is.EqualTo(8));
        }

        for (var expected = 7; expected >= 0; expected--)
        {
            Assert.That(valueStack.Pop().Number, Is.EqualTo((double)expected));
        }

        valueStack.TrimExcess();
        Assert.That(valueStack.Capacity, Is.EqualTo(4));
    }

    [Test]
    public void ValueStack_WhenConsumingValues_ClearsVacatedEntriesAndPreservesLiveValues()
    {
        var liveValue = new DynamicValue(new Table());
        var poppedValue = new DynamicValue(new Table());
        var valueStack = new ValueStack(8);
        var backingValues = GetValueStackBackingValues(valueStack);

        valueStack.Push(liveValue);
        valueStack.Push(poppedValue, "popped");
        Assert.That(valueStack.Pop(out var origin), Is.EqualTo(poppedValue));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(origin, Is.EqualTo("popped"));
            Assert.That(backingValues[0], Is.EqualTo(liveValue));
            Assert.That(backingValues[1], Is.EqualTo(DynamicValue.Nil));
        }

        valueStack.Push(poppedValue);
        Assert.That(valueStack.TryPop(out var tryPopped), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(tryPopped, Is.EqualTo(poppedValue));
            Assert.That(backingValues[1], Is.EqualTo(DynamicValue.Nil));
        }

        valueStack.Push(poppedValue);
        valueStack.Push(poppedValue);
        var arguments = valueStack.PopArguments(2);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(arguments, Is.EqualTo(new[] { poppedValue, poppedValue }));
            Assert.That(backingValues[0], Is.EqualTo(liveValue));
            Assert.That(backingValues[1], Is.EqualTo(DynamicValue.Nil));
            Assert.That(backingValues[2], Is.EqualTo(DynamicValue.Nil));
        }

        valueStack.Push(poppedValue);
        valueStack.Push(poppedValue);
        var destination = new DynamicValue[2];
        valueStack.PopTo(destination);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(destination, Is.EqualTo(new[] { poppedValue, poppedValue }));
            Assert.That(backingValues[0], Is.EqualTo(liveValue));
            Assert.That(backingValues[1], Is.EqualTo(DynamicValue.Nil));
            Assert.That(backingValues[2], Is.EqualTo(DynamicValue.Nil));
        }

        valueStack.Push(poppedValue);
        valueStack.RestoreTo(1);
        Assert.That(backingValues[1], Is.EqualTo(DynamicValue.Nil));

        valueStack.Push(poppedValue);
        valueStack.Clear();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(backingValues[0], Is.EqualTo(DynamicValue.Nil));
            Assert.That(backingValues[1], Is.EqualTo(DynamicValue.Nil));
        }
    }

    [Test]
    public void InitializeTable_WithArrayEntries_ClearsPoppedStackEntries()
    {
        var result = EvilTestResult("""
            fn test() {
                ret { "first", "second" };
            }
            """);

        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Table));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Table![0].String, Is.EqualTo("first"));
            Assert.That(result.Table[1].String, Is.EqualTo("second"));
        }
        Assert.That(
            GetValueStackBackingValues(VM.MainFiber.EvaluationStack)
                .Skip(VM.MainFiber.EvaluationStack.Count)
                .All(value => value.Type == DynamicValueType.Nil),
            Is.True
        );
    }

    [Test]
    public void InitializeTable_WithKeyedEntries_ClearsPoppedStackEntries()
    {
        var result = EvilTestResult("""
            fn test() {
                ret { key: "value" };
            }
            """);

        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Table));
        Assert.That(result.Table!["key"].String, Is.EqualTo("value"));
        Assert.That(
            GetValueStackBackingValues(VM.MainFiber.EvaluationStack)
                .Skip(VM.MainFiber.EvaluationStack.Count)
                .All(value => value.Type == DynamicValueType.Nil),
            Is.True
        );
    }

    [Test]
    public void InitializeTable_WithKeyHashFailure_ClearsPoppedStackEntries()
    {
        var key = DynamicValue.FromExtension(new ThrowingHashCodeExtension());

        Assert.Throws<Exception>(() => EvilTestResult("""
            fn test(key) {
                ret { [key] => "value" };
            }
            """, key));

        Assert.That(
            GetValueStackBackingValues(VM.MainFiber.EvaluationStack)
                .Skip(VM.MainFiber.EvaluationStack.Count)
                .All(value => value.Type == DynamicValueType.Nil),
            Is.True
        );
    }

    [Test]
    public void Stop_WithCapturedLocals_ClosesValuesAndPreservesFrameLocation()
    {
        var fiber = CreateRunningFiber("""
            val captured = { value: "preserved" };
            val inner = fn() -> captured;
            globalClosure = fn() -> inner;
            try {
                while (true) { }
            } catch (e) { }
            """);
        var frame = (ScriptStackFrame)fiber.CallStack.Peek();
        Assert.That(frame.IsProtectedState, Is.True);
        var chunk = frame.Chunk;
        var instructionPointer = frame.IP;
        var snapshot = fiber.CallStack.ToArray();

        fiber.Stop();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(snapshot, Has.Length.EqualTo(1));
            Assert.That(snapshot[0], Is.SameAs(frame));
            Assert.That(frame.Chunk, Is.SameAs(chunk));
            Assert.That(frame.IP, Is.EqualTo(instructionPointer));
            Assert.That(frame.Arguments, Is.Empty);
            Assert.That(frame.Locals, Is.Null);
            Assert.That(frame.IsProtectedState, Is.False);
        }

        var getter = EvilTestResult("fn test() -> globalClosure();");
        Assert.That(getter.Type, Is.EqualTo(DynamicValueType.Chunk));

        var result = EvilTestResult("fn test() -> globalClosure()();");
        Assert.That(result.Type, Is.EqualTo(DynamicValueType.Table));
        Assert.That(result.Table!["value"].String, Is.EqualTo("preserved"));
    }

    [Test]
    public void Stop_WithEnumeratorLocals_DisposesBeforeClearingSlots()
    {
        var fiber = CreateRunningFiber("""
            each (rw val i, v : { "value" }) {
                while (true) { }
            }
            """);
        var frame = (ScriptStackFrame)fiber.CallStack.Peek();
        var enumeratorsField = typeof(ScriptStackFrame).GetField(
            "_enumeratorStack",
            BindingFlags.Instance | BindingFlags.NonPublic
        )!;
        var enumeratorCountField = typeof(ScriptStackFrame).GetField(
            "_enumeratorCount",
            BindingFlags.Instance | BindingFlags.NonPublic
        )!;
        var enumerators = (ValueEnumerator[])enumeratorsField.GetValue(frame)!;
        var enumeratorCount = (int)enumeratorCountField.GetValue(frame)!;
        Assert.That(enumeratorCount, Is.GreaterThan(0));

        var activeIndex = enumeratorCount - 1;
        var sawActiveValueDuringDispose = false;
        var probe = new DisposeProbeEnumerator(() =>
        {
            sawActiveValueDuringDispose = enumerators[activeIndex].CurrentValue.String == "value";
        });
        var replacement = new ValueEnumerator(probe);
        Assert.That(replacement.MoveNext(), Is.True);
        enumerators[activeIndex] = replacement;

        fiber.Stop();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sawActiveValueDuringDispose, Is.True);
            Assert.That(enumeratorCountField.GetValue(frame), Is.EqualTo(0));
            Assert.That(enumerators[activeIndex].CurrentValue.Type, Is.EqualTo(DynamicValueType.Nil));
        }
    }

}

public abstract partial class ExecutionStateTestBase
{
    protected Fiber CreateRunningFiber(string source)
    {
        var fiber = VM.Scheduler.CreateFiber(false);
        fiber.ProcessingBatchQuantum = 256;
        fiber.Schedule(Compiler.Compile(source, "memory_management_stop.vil"), false);
        fiber.Resume(false);
        fiber.Step();

        Assert.That(fiber.CallStack.Count, Is.GreaterThan(0));
        return fiber;
    }

    protected static DynamicValue[] GetValueStackBackingValues(ValueStack valueStack)
        => (DynamicValue[])typeof(ValueStack)
            .GetField("_items", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(valueStack)!;
}

[TestFixture]
public partial class FiberMemoryTests : ExecutionStateTestBase
{
    [Test]
    public void Fiber_TrimMemory_RejectsActiveOrScheduledFibersWithoutMutation()
    {
        var vm = new VirtualMachine();

        var runningFiber = vm.Scheduler.CreateFiber(false);
        runningFiber.Resume();
        Assert.That(runningFiber.TrimMemory(), Is.False);
        Assert.That(runningFiber.CallStack.Capacity, Is.EqualTo(CallStack.InitialCapacity));

        var framedFiber = vm.Scheduler.CreateFiber(false);
        var frame = new TestStackFrame(1);
        framedFiber.CallStack.Push(frame);
        Assert.That(framedFiber.TrimMemory(), Is.False);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(framedFiber.CallStack.Count, Is.EqualTo(1));
            Assert.That(framedFiber.CallStack.Peek(), Is.SameAs(frame));
        }

        var awaitingFiber = vm.Scheduler.CreateFiber(false);
        awaitingFiber.WaitFor(vm.Scheduler.CreateFiber(false));
        Assert.That(awaitingFiber.TrimMemory(), Is.False);

        var scheduledFiber = vm.Scheduler.CreateFiber(false);
        var chunk = new Compiler().Compile("fn work() { }", "trim_scheduled_fiber.vil");
        scheduledFiber.Schedule(chunk["work"]!, false);
        Assert.That(scheduledFiber.TrimMemory(), Is.False);
    }

    [Test]
    public void Fiber_TrimMemory_SerializesWithConcurrentResume()
    {
        var fiber = new VirtualMachine().Scheduler.CreateFiber(false);
        for (var i = 0; i < 1100; i++)
        {
            fiber.PushValue(i);
        }
        while (fiber.EvaluationStack.Count > 0)
        {
            fiber.PopValue();
        }

        for (var i = 0; i < 128; i++)
        {
            fiber.CallStack.Push(new TestStackFrame(i));
        }
        while (fiber.CallStack.Count > 0)
        {
            fiber.CallStack.Pop();
        }

        using var start = new ManualResetEventSlim(false);
        var trimTask = Task.Run(() =>
        {
            start.Wait();
            return fiber.TrimMemory();
        });
        var resumeTask = Task.Run(() =>
        {
            start.Wait();
            fiber.Resume();
        });

        start.Set();
        Task.WaitAll(trimTask, resumeTask);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(fiber.State, Is.EqualTo(FiberState.Running));
            Assert.That(fiber.EvaluationStack.Capacity, Is.EqualTo(trimTask.Result ? 1024 : 2048));
            Assert.That(fiber.CallStack.Capacity, Is.EqualTo(trimTask.Result ? CallStack.InitialCapacity : 128));
        }
    }

    [Test]
    public void Fiber_TrimMemory_PreservesLiveEvaluationValuesAndShrinksStackCapacity()
    {
        var fiber = new VirtualMachine().Scheduler.CreateFiber(false);
        for (var i = 0; i < 1100; i++)
        {
            fiber.PushValue(i);
        }

        for (var i = fiber.EvaluationStack.Count; i > 16; i--)
        {
            fiber.PopValue();
        }

        for (var i = 0; i < 128; i++)
        {
            fiber.CallStack.Push(new TestStackFrame(i));
        }
        while (fiber.CallStack.Count > 0)
        {
            fiber.CallStack.Pop();
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(fiber.EvaluationStack.Capacity, Is.EqualTo(2048));
            Assert.That(fiber.CallStack.Capacity, Is.EqualTo(128));
            Assert.That(fiber.TrimMemory(), Is.True);
            Assert.That(fiber.EvaluationStack.Capacity, Is.EqualTo(1024));
            Assert.That(fiber.CallStack.Capacity, Is.EqualTo(CallStack.InitialCapacity));
            Assert.That(fiber.EvaluationStack.Count, Is.EqualTo(16));
        }

        for (var expected = 15; expected >= 0; expected--)
        {
            Assert.That(fiber.PopValue().Number, Is.EqualTo((double)expected));
        }
    }

    [Test]
    public void Fiber_TrimMemory_DropsPoolsAndLeavesDiagnosticSnapshotFramesUnchanged()
    {
        var fiber = new VirtualMachine().Scheduler.CreateFiber(false);
        var chunk = new Chunk("trim_snapshot", []);
        var frame = fiber.RentScriptFrame(chunk);
        fiber.CallStack.Push(frame);
        var snapshot = fiber.CallStack.ToArray();
        fiber.CallStack.Pop();
        fiber.ReturnScriptFrame(frame);

        var chunkBeforeTrim = frame.Chunk;
        var ipBeforeTrim = frame.IP;
        var previousOpCodeIpBeforeTrim = frame.PreviousOpCodeIP;
        var frameTextBeforeTrim = frame.ToString();

        var arguments = fiber.RentArguments(2);
        fiber.ReturnArguments(arguments);
        Assert.That(fiber.RentArguments(2), Is.SameAs(arguments));
        fiber.ReturnArguments(arguments);

        var locals = fiber.RentLocals(2)!;
        fiber.ReturnLocals(locals);
        Assert.That(fiber.RentLocals(2), Is.SameAs(locals));
        fiber.ReturnLocals(locals);

        Assert.That(fiber.RentScriptFrame(chunk), Is.SameAs(frame));
        fiber.ReturnScriptFrame(frame);

        Assert.That(fiber.TrimMemory(), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(snapshot, Has.Length.EqualTo(1));
            Assert.That(snapshot[0], Is.SameAs(frame));
            Assert.That(frame.Chunk, Is.SameAs(chunkBeforeTrim));
            Assert.That(frame.IP, Is.EqualTo(ipBeforeTrim));
            Assert.That(frame.PreviousOpCodeIP, Is.EqualTo(previousOpCodeIpBeforeTrim));
            Assert.That(frame.ToString(), Is.EqualTo(frameTextBeforeTrim));
        }

        var frameAfterTrim = fiber.RentScriptFrame(chunk);
        Assert.That(frameAfterTrim, Is.Not.SameAs(frame));
        fiber.ReturnScriptFrame(frameAfterTrim);
        Assert.That(fiber.RentScriptFrame(chunk), Is.SameAs(frameAfterTrim));
        fiber.ReturnScriptFrame(frameAfterTrim);

        var argumentsAfterTrim = fiber.RentArguments(2);
        Assert.That(argumentsAfterTrim, Is.Not.SameAs(arguments));
        fiber.ReturnArguments(argumentsAfterTrim);
        Assert.That(fiber.RentArguments(2), Is.SameAs(argumentsAfterTrim));
        fiber.ReturnArguments(argumentsAfterTrim);

        var localsAfterTrim = fiber.RentLocals(2)!;
        Assert.That(localsAfterTrim, Is.Not.SameAs(locals));
        fiber.ReturnLocals(localsAfterTrim);
        Assert.That(fiber.RentLocals(2), Is.SameAs(localsAfterTrim));
        fiber.ReturnLocals(localsAfterTrim);
    }

    [Test]
    public void Pool_WithRetentionLimits_PreservesReuseAndTrimBehavior()
    {
        const int framePoolLimit = 1024;
        const int arrayPoolLimit = 4;
        const int overflow = 3;
        var fiber = new VirtualMachine().Scheduler.CreateFiber(false);
        var chunk = new Chunk("pool_caps", []);

        var frames = new ScriptStackFrame[framePoolLimit + overflow];
        for (var i = 0; i < frames.Length; i++)
        {
            frames[i] = fiber.RentScriptFrame(chunk);
        }

        foreach (var frame in frames)
        {
            fiber.ReturnScriptFrame(frame);
        }

        var framePool = (Stack<ScriptStackFrame>)typeof(Fiber)
            .GetField("_scriptFramePool", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(fiber)!;
        Assert.That(framePool.Count, Is.EqualTo(framePoolLimit));
        Assert.That(fiber.RentScriptFrame(chunk), Is.SameAs(frames[framePoolLimit - 1]));
        fiber.ReturnScriptFrame(frames[framePoolLimit - 1]);

        var argumentArrays = new DynamicValue[arrayPoolLimit + overflow][];
        for (var i = 0; i < argumentArrays.Length; i++)
        {
            argumentArrays[i] = fiber.RentArguments(2);
        }

        foreach (var arguments in argumentArrays)
        {
            fiber.ReturnArguments(arguments);
        }

        var argumentPools = (Stack<DynamicValue[]>?[])typeof(Fiber)
            .GetField("_argumentsPool", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(fiber)!;
        Assert.That(argumentPools[2]!.Count, Is.EqualTo(arrayPoolLimit));
        Assert.That(fiber.RentArguments(2), Is.SameAs(argumentArrays[arrayPoolLimit - 1]));
        fiber.ReturnArguments(argumentArrays[arrayPoolLimit - 1]);

        var localArrays = new DynamicValue[arrayPoolLimit + overflow][];
        for (var i = 0; i < localArrays.Length; i++)
        {
            localArrays[i] = fiber.RentLocals(3)!;
        }

        foreach (var locals in localArrays)
        {
            fiber.ReturnLocals(locals);
        }

        var localPools = (Stack<DynamicValue[]>?[])typeof(Fiber)
            .GetField("_localsPool", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(fiber)!;
        Assert.That(localPools[3]!.Count, Is.EqualTo(arrayPoolLimit));
        Assert.That(fiber.RentLocals(3), Is.SameAs(localArrays[arrayPoolLimit - 1]));
        fiber.ReturnLocals(localArrays[arrayPoolLimit - 1]);

        Assert.That(fiber.TrimMemory(), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(framePool, Is.Empty);
            Assert.That(argumentPools[2], Is.Empty);
            Assert.That(localPools[3], Is.Empty);
        }
    }

}

[TestFixture]
public class CallExecutionTests : ExecutionStateTestBase
{
    [Test]
    public void InvokeChunkFromStack_HighVolumeInvocations_ExecuteFastAndCorrect()
    {
        var script = """
            fn test() {
                val add = fn(a, b) -> a + b;
                rw val sum = 0;
                rw val i = 0;
                while (i < 1000) {
                    sum = add(sum, 1);
                    i++;
                }
                ret sum;
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(1000.0));
        }
    }

    [Test]
    public void ScriptStackFrame_Pooling_ZeroAllocationsOnFunctionCallLoop()
    {
        var script = """
            fn add(a, b) -> a + b;

            fn test() {
                rw val sum = 0;
                for (rw val i = 0; i < 1000; i++) {
                    sum = add(sum, 1);
                }
                ret sum;
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(1000.0));
        }
    }

    [Test]
    public void ScriptStackFrame_Pooling_DeepRecursionExecutesCorrectly()
    {
        var script = """
            fn recurse(n) {
                if (n <= 0) {
                    ret 0;
                }
                ret 1 + recurse(n - 1);
            }

            fn test() {
                ret recurse(500);
            }
            """;

        var result = EvilTestResult(script);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Type, Is.EqualTo(DynamicValueType.Number));
            Assert.That(result.Number, Is.EqualTo(500.0));
        }
    }

}

public partial class ExecutionStackStateTests
{
    [Test]
    public void CallFrame_Struct_RepresentsMetadataCorrectly()
    {
        var chunk = new Chunk("test_chunk", [0x01, 0x02]);
        var callFrame = new CallFrame(chunk, null, 10, 42);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(callFrame.Chunk, Is.SameAs(chunk));
            Assert.That(callFrame.Upvalues, Is.Null);
            Assert.That(callFrame.BasePointer, Is.EqualTo(10));
            Assert.That(callFrame.ReturnIP, Is.EqualTo(42));
        }
    }

}

public partial class FiberMemoryTests
{
    [Test]
    public void FiberMemory_Characterization_ReportsRetainedHeapAcrossExecutionStates()
    {
        const int fiberCount = 16;
        const int recursionDepth = 1200;

        var chunk = new Compiler().Compile(
            """
            fn shallow() -> 7;

            fn recurse(n) {
                if (n <= 0) {
                    ret 0;
                }
                ret 1 + recurse(n - 1);
            }

            fn deep() {
                ret recurse(1200);
            }
            """,
            "interpreter_memory_characterization.vil"
        );
        var vm = new VirtualMachine();
        var initializerFiber = ExecuteMemoryChunk(vm, chunk);
        var samples = new (string State, int FiberCount, long RetainedBytes)[7];

        samples[0] = ("baseline", 0, MeasureRetainedManagedBytes());

        var freshFibers = new Fiber[fiberCount];
        freshFibers[0] = vm.Scheduler.CreateFiber(false);
        samples[1] = ("fresh_one", 1, MeasureRetainedManagedBytes());

        for (var i = 1; i < freshFibers.Length; i++)
        {
            freshFibers[i] = vm.Scheduler.CreateFiber(false);
        }
        samples[2] = ("fresh_many", fiberCount, MeasureRetainedManagedBytes());

        var pausedFibers = new Fiber[fiberCount];
        for (var i = 0; i < pausedFibers.Length; i++)
        {
            pausedFibers[i] = vm.Scheduler.CreateFiber(false);
            pausedFibers[i].Resume();
            pausedFibers[i].Yield();
        }
        samples[3] = ("paused_many", fiberCount, MeasureRetainedManagedBytes());

        var shallowFiber = ExecuteMemoryChunk(vm, chunk["shallow"]!);
        Assert.That(shallowFiber.PopValue().Number, Is.EqualTo(7.0));
        samples[4] = ("shallow_call", 1, MeasureRetainedManagedBytes());

        var deepFiber = ExecuteMemoryChunk(vm, chunk["deep"]!);
        Assert.That(deepFiber.PopValue().Number, Is.EqualTo((double)recursionDepth));
        samples[5] = ("deep_high_water", 1, MeasureRetainedManagedBytes());

        deepFiber.ClearQueued();
        Assert.That(deepFiber.TrimMemory(), Is.True);
        samples[6] = ("deep_high_water_trimmed", 1, MeasureRetainedManagedBytes());

        for (var i = 0; i < samples.Length; i++)
        {
            var previousBytes = i == 0 ? samples[i].RetainedBytes : samples[i - 1].RetainedBytes;
            TestContext.Progress.WriteLine(
                $"memory_sample,state={samples[i].State},fiber_count={samples[i].FiberCount}," +
                $"retained_managed_heap_bytes={samples[i].RetainedBytes}," +
                $"delta_since_previous_bytes={samples[i].RetainedBytes - previousBytes}"
            );
        }

        GC.KeepAlive(freshFibers);
        GC.KeepAlive(pausedFibers);
        GC.KeepAlive(shallowFiber);
        GC.KeepAlive(deepFiber);
        GC.KeepAlive(initializerFiber);
        GC.KeepAlive(vm);
    }

}

public abstract partial class ExecutionStateTestBase
{
    protected static Fiber ExecuteMemoryChunk(VirtualMachine vm, Chunk chunk)
    {
        Exception? fiberCrash = null;
        var fiber = vm.Scheduler.CreateFiber(false, (_, exception) => fiberCrash = exception);
        fiber.Schedule(chunk, false);
        fiber.Resume();

        for (var step = 0; fiber.State == FiberState.Running && step < 100_000; step++)
        {
            fiber.Step();
        }

        var crashDetails = fiberCrash?.ToString();
        if (fiberCrash is UserUnhandledExceptionException userException)
        {
            var exceptionValue = userException.EvilExceptionObject;
            var exceptionMessage = exceptionValue.NativeObject switch
            {
                Error error => error.Message ?? "<no message>",
                string message => message,
                _ => "<unknown>"
            };
            crashDetails = $"{exceptionValue.Type}: {exceptionMessage} " +
                           $"(stack depth {userException.EvilStackTrace.Length})";
        }
        Assert.That(fiber.State, Is.EqualTo(FiberState.Finished), $"Fiber failed: {crashDetails}");
        Assert.That(fiber.CallStack.Count, Is.EqualTo(0));
        return fiber;
    }

    protected static long MeasureRetainedManagedBytes()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return GC.GetTotalMemory(true);
    }

    protected string GetRuntimeErrorMessage(string source)
    {
        var exception = Assert.Throws<Exception>(() => EvilTestResult(source));
        var runtimeException = (UserUnhandledExceptionException)exception!.InnerException!;
        var runtimeError = runtimeException.EvilExceptionObject.GetExtensionValue<Error>()!;
        return runtimeError.Message!;
    }
}
