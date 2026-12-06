namespace EVIL.Assessment.Benchmarks.Scheduler;

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Concurrency;

internal sealed class ExecutionBenchmarks
{
    private readonly SchedulerBenchmarkOptions _options;

    public ExecutionBenchmarks(SchedulerBenchmarkOptions options)
    {
        _options = options;
    }

    public void Run(string? workloadFilter = null)
    {
        var eachValues = string.Join(", ", Enumerable.Range(1, SchedulerBenchmarkOptions.EachValuesPerIteration));
        var eachLoopWorkloads = new (string Name, string Source, int LocalStoreCount)[]
        {
            ("each_value_only", $$"""
                fn work() {
                    val values = { {{eachValues}} };
                    rw val pass = 0;
                    while (pass < {{SchedulerBenchmarkOptions.EachOuterIterations}}) {
                        each (rw val value : values) {}
                        pass += 1;
                    }
                    ret pass;
                }
                """, 1),
            ("each_key_value", $$"""
                fn work() {
                    val values = { {{eachValues}} };
                    rw val pass = 0;
                    while (pass < {{SchedulerBenchmarkOptions.EachOuterIterations}}) {
                        each (rw val key, value : values) {}
                        pass += 1;
                    }
                    ret pass;
                }
                """, 2)
        };

        var callHeavySource = $$"""
            fn leaf(x) -> x + 1;
            fn work() {
                rw val i = 0;
                rw val value = 0;
                while (i < {{SchedulerBenchmarkOptions.CallInvocationsPerFiber}}) {
                    value = leaf(value);
                    i += 1;
                }
                ret value;
            }
            """;
        var recursiveSource = $$"""
            fn recurse(n) {
                if (n <= 0) {
                    ret 0;
                }
                ret 1 + recurse(n - 1);
            }
            fn work() {
                rw val i = 0;
                rw val value = 0;
                while (i < {{SchedulerBenchmarkOptions.RecursiveIterationsPerFiber}}) {
                    value += recurse({{SchedulerBenchmarkOptions.RecursiveDepth}});
                    i += 1;
                }
                ret value;
            }
            """;

        var executionWorkloads = new (string Name, string Source)[]
        {
            ("local_increment_loop", $$"""
                fn work() {
                    rw val i = 0;
                    val limit = {{SchedulerBenchmarkOptions.IterationsPerFiber}};
                    while (i < limit) {
                        i++;
                    }
                    ret i;
                }
                """),
            ("condition_branch_loop", $$"""
                fn work() {
                    rw val i = 0;
                    val limit = {{SchedulerBenchmarkOptions.IterationsPerFiber}};
                    while (i < limit) {
                        i += 1;
                    }
                    ret i;
                }
                """),
            ("variable_update", $$"""
                fn work() {
                    rw val value = 0;
                    rw val i = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        value += 1;
                        value *= 2;
                        value /= 2;
                        i++;
                    }
                    ret value;
                }
                """),
            ("comparison_branch", $$"""
                fn work() {
                    rw val i = 0;
                    rw val value = 0;
                    val limit = {{SchedulerBenchmarkOptions.IterationsPerFiber / 2}};
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        if (i < limit) {
                            value += 1;
                        } else {
                            value -= 1;
                        }
                        i++;
                    }
                    ret value;
                }
                """),
            ("property_access", $$"""
                fn work() {
                    val state = { counter: 0 };
                    rw val i = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        state.counter += 1;
                        i++;
                    }
                    ret state.counter;
                }
                """),
            ("index_access", $$"""
                fn work() {
                    val state = { 0 };
                    rw val i = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        state[0] += 1;
                        i++;
                    }
                    ret state[0];
                }
                """),
            ("call_setup", $$"""
                fn update(value, amount) -> value + amount;
                fn work() {
                    rw val i = 0;
                    rw val value = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        value = update(value, 1);
                        i++;
                    }
                    ret value;
                }
                """),
            ("mixed_fusion_candidates", $$"""
                fn update(value, amount) -> value + amount;
                fn work() {
                    val state = { counter: 0 };
                    rw val i = 0;
                    rw val value = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        value = update(value, 1);
                        state.counter += 1;
                        if (i < {{SchedulerBenchmarkOptions.IterationsPerFiber / 2}}) {
                            value += state.counter;
                        }
                        i++;
                    }
                    ret value + state.counter;
                }
                """),
            ("for_loop_control", $$"""
                fn work() {
                    for (rw val i = 0; i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}; i++) {}
                    ret i;
                }
                """),
            ("for_loop_arithmetic", $$"""
                fn work() {
                    rw val value = 0;
                    for (rw val i = 0; i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}; i++) {
                        value = value + 1;
                        value = value * 2;
                        value = value / 2;
                    }
                    ret value;
                }
                """),
            ("arithmetic", $$"""
                fn work() {
                    rw val i = 0;
                    rw val value = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        value = value + 1;
                        value = value * 2;
                        value = value / 2;
                        i += 1;
                    }
                    ret value;
                }
                """),
            ("local_access", $$"""
                fn work() {
                    rw val i = 0;
                    rw val a = 0;
                    rw val b = 0;
                    rw val c = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        a = b + 1;
                        b = c + 1;
                        c = a + 1;
                        i += 1;
                    }
                    ret a + b + c;
                }
                """),
            ("branching", $$"""
                fn work() {
                    rw val i = 0;
                    rw val value = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        if (i < {{SchedulerBenchmarkOptions.IterationsPerFiber / 2}}) {
                            value += 1;
                        } else {
                            value -= 1;
                        }
                        i += 1;
                    }
                    ret value;
                }
                """),
            ("expression_stack", $$"""
                fn work() {
                    rw val i = 0;
                    rw val value = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        value = (((value + 1) + 2) + 3) + ((4 + 5) + (6 + 7));
                        i += 1;
                    }
                    ret value;
                }
                """),
            ("argument_transfer", $$"""
                fn leaf(a, b, c, d, e) -> a + b + c + d + e;
                fn work() {
                    rw val i = 0;
                    rw val value = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        value = leaf(value, 1, 2, 3, 4);
                        i += 1;
                    }
                    ret value;
                }
                """),
            ("argument_transfer_2", $$"""
                fn leaf(a, b) -> a + b;
                fn work() {
                    rw val i = 0;
                    rw val value = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        value = leaf(value, 1);
                        i += 1;
                    }
                    ret value;
                }
                """),
            ("argument_transfer_4", $$"""
                fn leaf(a, b, c, d) -> a + b + c + d;
                fn work() {
                    rw val i = 0;
                    rw val value = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        value = leaf(value, 1, 2, 3);
                        i += 1;
                    }
                    ret value;
                }
                """),
            ("argument_access", $$"""
                fn leaf(value) -> value + 1;
                fn work() {
                    rw val i = 0;
                    rw val value = 0;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        value = leaf(value);
                        i += 1;
                    }
                    ret value;
                }
                """),
            ("closure_access", $$"""
                fn work() {
                    rw val i = 0;
                    rw val value = 0;
                    val increment = fn() -> value + 1;
                    while (i < {{SchedulerBenchmarkOptions.IterationsPerFiber}}) {
                        value = increment();
                        i += 1;
                    }
                    ret value;
                }
                """)
        };

        if (workloadFilter != null
            && !executionWorkloads.Any(workload => workload.Name == workloadFilter))
        {
            throw new ArgumentException(
                $"Unknown execution workload '{workloadFilter}'.",
                nameof(workloadFilter)
            );
        }

        foreach (var activeFiberCount in new[] { 1, 8 })
        {
            for (var repetition = 1; repetition <= _options.Repetitions; repetition++)
            {
                var fusionOrder = repetition % 2 == 0
                    ? new[] { false, true }
                    : new[] { true, false };
                foreach (var enableFusion in fusionOrder)
                {
                    if (workloadFilter == null)
                    {
                        WriteExecutionWorkloadResult(
                            "call_heavy_invocations",
                            callHeavySource,
                            activeFiberCount,
                            repetition,
                            SchedulerBenchmarkOptions.CallInvocationsPerFiber,
                            enableFusion
                        );

                        WriteExecutionWorkloadResult(
                            $"recursive_calls_depth_{SchedulerBenchmarkOptions.RecursiveDepth}",
                            recursiveSource,
                            activeFiberCount,
                            repetition,
                            (SchedulerBenchmarkOptions.RecursiveDepth + 1) * SchedulerBenchmarkOptions.RecursiveIterationsPerFiber,
                            enableFusion
                        );
                    }

                    foreach (var (workload, source) in executionWorkloads)
                    {
                        if (workloadFilter != null && workload != workloadFilter)
                        {
                            continue;
                        }

                        WriteExecutionWorkloadResult(
                            workload,
                            source,
                            activeFiberCount,
                            repetition,
                            SchedulerBenchmarkOptions.IterationsPerFiber,
                            enableFusion
                        );
                    }

                    if (workloadFilter == null)
                    {
                        foreach (var (workload, source, localStoreCount) in eachLoopWorkloads)
                        {
                            WriteExecutionWorkloadResult(
                                workload,
                                source,
                                activeFiberCount,
                                repetition,
                                SchedulerBenchmarkOptions.EachOuterIterations * SchedulerBenchmarkOptions.EachValuesPerIteration,
                                enableFusion,
                                localStoreCount
                            );
                        }
                    }
                }
            }
        }
    }

    private void WriteExecutionWorkloadResult(
        string workload,
        string source,
        int fiberCount,
        int repetition,
        int operationsPerFiber,
        bool enableFusion,
        int expectedEachHeaderLocalStoreCount = 0)
    {
        var vm = new VirtualMachine();
        var sourceChunk = new Compiler().Compile(source, $"scheduler_{workload}.vil");
        var workChunk = sourceChunk["work"]!;
        if (expectedEachHeaderLocalStoreCount > 0)
        {
            ValidateEachHeader(workChunk, expectedEachHeaderLocalStoreCount);
        }

        var planAllocationStart = GC.GetTotalAllocatedBytes(true);
        var planBuild = Stopwatch.StartNew();
        _ = enableFusion ? workChunk.ExecutionPlan : workChunk.UnfusedExecutionPlan;
        planBuild.Stop();
        var planAllocatedBytes = GC.GetTotalAllocatedBytes() - planAllocationStart;
        var planMode = enableFusion ? "fused" : "unfused";
        BenchmarkResultWriter.WriteRow(
            $"plan_build_{planMode}",
            workload,
            fiberCount,
            repetition,
            planBuild.Elapsed.TotalMilliseconds,
            null,
            null,
            planAllocatedBytes,
            null,
            null,
            null
        );

        var crashCount = 0;
        Exception? fiberCrash = null;
        FiberCrashHandler crashHandler = (_, exception) =>
        {
            Interlocked.Increment(ref crashCount);
            Interlocked.CompareExchange(ref fiberCrash, exception, null);
        };

        var initializerFiber = vm.Scheduler.CreateFiber(false, crashHandler);
        initializerFiber.EnableExecutionPlanFusion = enableFusion;
        initializerFiber.Schedule(sourceChunk, false);
        initializerFiber.Resume();
        for (var step = 0; initializerFiber.State == FiberState.Running && step < 100_000; step++)
        {
            initializerFiber.Step();
        }
        if (initializerFiber.State != FiberState.Finished || crashCount != 0)
        {
            throw new InvalidOperationException(
                $"Benchmark source initialization failed: {SchedulerBenchmarkSupport.DescribeCrash(fiberCrash)}"
            );
        }
        crashCount = 0;
        fiberCrash = null;

        var fibers = new Fiber[fiberCount];

        for (var i = 0; i < fibers.Length; i++)
        {
            fibers[i] = SchedulerBenchmarkSupport.CreatePausedFiber(
                vm,
                _options.ProcessingBatchQuantum,
                crashHandler
            );
            fibers[i].EnableExecutionPlanFusion = enableFusion;
        }

        var warmupFiber = SchedulerBenchmarkSupport.CreatePausedFiber(
            vm,
            _options.ProcessingBatchQuantum,
            crashHandler
        );
        warmupFiber.EnableExecutionPlanFusion = enableFusion;
        var schedulerThread = SchedulerBenchmarkSupport.StartScheduler(vm);

        try
        {
            warmupFiber.Schedule(workChunk, false);
            warmupFiber.Resume();
            SchedulerBenchmarkSupport.WaitForFiberCount(vm, fiberCount + 1);
            if (crashCount != 0)
            {
                throw new InvalidOperationException(
                    $"{crashCount} warmup fibers crashed: {SchedulerBenchmarkSupport.DescribeCrash(fiberCrash)}"
                );
            }

            var allocationStart = GC.GetTotalAllocatedBytes(true);
            using var process = Process.GetCurrentProcess();
            process.Refresh();
            var cpuStart = process.TotalProcessorTime;
            var wall = Stopwatch.StartNew();

            for (var i = 0; i < fibers.Length; i++)
            {
                fibers[i].Schedule(workChunk, false);
                fibers[i].Resume();
            }

            SchedulerBenchmarkSupport.WaitForFiberCount(vm, 1);
            if (crashCount != 0)
            {
                throw new InvalidOperationException(
                    $"{crashCount} active fibers crashed: {SchedulerBenchmarkSupport.DescribeCrash(fiberCrash)}"
                );
            }

            wall.Stop();
            process.Refresh();

            var cpu = process.TotalProcessorTime - cpuStart;
            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            var operations = (double)fiberCount * operationsPerFiber;
            var retainedManagedHeapBytes = BenchmarkStatistics.MeasureRetainedManagedBytes();

            BenchmarkResultWriter.WriteRow(
                $"warm_{planMode}",
                workload,
                fiberCount,
                repetition,
                wall.Elapsed.TotalMilliseconds,
                cpu.TotalMilliseconds,
                null,
                allocatedBytes,
                operations / wall.Elapsed.TotalSeconds,
                null,
                null,
                retainedManagedHeapBytes
            );
        }
        finally
        {
            SchedulerBenchmarkSupport.StopScheduler(vm, schedulerThread);
        }
    }

    private static void ValidateEachHeader(Chunk chunk, int expectedLocalStoreCount)
    {
        var instructions = InstructionDecoder.Decode(chunk).Instructions;
        for (var index = 0; index + 2 < instructions.Count; index++)
        {
            if (instructions[index].OpCode != OpCode.NEXT
                || instructions[index + 1].OpCode != OpCode.FJMP
                || instructions[index + 1].BranchTargets.Count == 0)
            {
                continue;
            }

            var localStoreCount = 0;
            var nextIndex = index + 2;
            while (nextIndex < instructions.Count && IsSetLocal(instructions[nextIndex].OpCode))
            {
                localStoreCount++;
                nextIndex++;
            }

            if (localStoreCount == expectedLocalStoreCount)
            {
                return;
            }
        }

        throw new InvalidOperationException(
            $"Expected an each header with {expectedLocalStoreCount} local store(s) in chunk '{chunk.Name}'."
        );
    }

    private static bool IsSetLocal(OpCode opCode)
        => opCode is OpCode.SETLOCAL
                    or OpCode.SETLOCAL_0
                    or OpCode.SETLOCAL_1
                    or OpCode.SETLOCAL_2
                    or OpCode.SETLOCAL_3
                    or OpCode.SETLOCAL_B;
}