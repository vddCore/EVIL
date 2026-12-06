namespace EVIL.Assessment.Benchmarks.Scheduler;

using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;
using EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Concurrency;

internal static class Program
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(10);
    private static ushort _processingBatchQuantum = 128;

    private static async Task<int> Main(string[] args)
    {
        if (args.FirstOrDefault() == "protected-regions")
        {
            return ProtectedRegionBenchmarks.Run([..args.Skip(1)]);
        }

        var duration = TimeSpan.FromSeconds(args.Length > 0 ? int.Parse(args[0]) : 1);
        var repetitions = args.Length > 1 ? int.Parse(args[1]) : 3;
        
        _processingBatchQuantum = args.Length > 2 
            ? ushort.Parse(args[2])
            : (ushort)128;
        
        const int latencySamples = 50;
        const int iterationsPerFiber = 100_000;
        const int callInvocationsPerFiber = 100_000;
        const int recursiveDepth = 1_200;
        const int recursiveIterationsPerFiber = 10;
        const int completionWaitIterations = 10_000;
        const int eachOuterIterations = 10_000;
        const int eachValuesPerIteration = 32;

        var eachValues = string.Join(", ", Enumerable.Range(1, eachValuesPerIteration));
        var eachLoopWorkloads = new (string Name, string Source, int LocalStoreCount)[]
        {
            ("each_value_only", $$"""
                fn work() {
                    val values = { {{eachValues}} };
                    rw val pass = 0;
                    while (pass < {{eachOuterIterations}}) {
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
                    while (pass < {{eachOuterIterations}}) {
                        each (rw val key, value : values) {}
                        pass += 1;
                    }
                    ret pass;
                }
                """, 2)
        };

        Console.WriteLine($"# runtime={RuntimeInformation.FrameworkDescription}");
        Console.WriteLine($"# os={RuntimeInformation.OSDescription}");
        Console.WriteLine($"# processors={Environment.ProcessorCount}");
        Console.WriteLine($"# server_gc={GCSettings.IsServerGC}");
        Console.WriteLine($"# idle_duration_ms={duration.TotalMilliseconds.ToString(CultureInfo.InvariantCulture)}");
        Console.WriteLine($"# repetitions={repetitions}");
        Console.WriteLine($"# fiber_processing_batch_quantum={_processingBatchQuantum}");
        Console.WriteLine($"# active_iterations_per_fiber={iterationsPerFiber}");
        Console.WriteLine($"# call_heavy_invocations_per_fiber={callInvocationsPerFiber}");
        Console.WriteLine($"# recursive_depth={recursiveDepth}");
        Console.WriteLine($"# recursive_iterations_per_fiber={recursiveIterationsPerFiber}");
        Console.WriteLine($"# each_outer_iterations_per_fiber={eachOuterIterations}");
        Console.WriteLine($"# each_values_per_iteration={eachValuesPerIteration}");
        Console.WriteLine($"# latency_samples_per_repetition={latencySamples}");
        Console.WriteLine($"# completion_wait_iterations={completionWaitIterations}");
        Console.WriteLine("metric,workload,fiber_count,repetition,wall_ms,cpu_ms,cpu_percent,allocated_bytes,operations_per_second,p50_us,p95_us,retained_managed_heap_bytes");

        foreach (var state in new[] { "paused", "awaiting" })
        {
            foreach (var fiberCount in new[] { 0, 100, 1000 })
            {
                for (var repetition = 1; repetition <= repetitions; repetition++)
                {
                    WriteIdleResult(state, fiberCount, repetition, duration);
                }
            }
        }

        foreach (var activeFiberCount in new[] { 1, 8 })
        {
            for (var repetition = 1; repetition <= repetitions; repetition++)
            {
                WriteActiveResult(activeFiberCount, repetition, iterationsPerFiber);
            }
        }

        var callHeavySource = $$"""
            fn leaf(x) -> x + 1;
            fn work() {
                rw val i = 0;
                rw val value = 0;
                while (i < {{callInvocationsPerFiber}}) {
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
                while (i < {{recursiveIterationsPerFiber}}) {
                    value += recurse({{recursiveDepth}});
                    i += 1;
                }
                ret value;
            }
            """;

        var executionWorkloads = new (string Name, string Source)[]
        {
            ("arithmetic", $$"""
                fn work() {
                    rw val i = 0;
                    rw val value = 0;
                    while (i < {{iterationsPerFiber}}) {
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
                    while (i < {{iterationsPerFiber}}) {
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
                    while (i < {{iterationsPerFiber}}) {
                        if (i < {{iterationsPerFiber / 2}}) {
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
                    while (i < {{iterationsPerFiber}}) {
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
                    while (i < {{iterationsPerFiber}}) {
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
                    while (i < {{iterationsPerFiber}}) {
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
                    while (i < {{iterationsPerFiber}}) {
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
                    while (i < {{iterationsPerFiber}}) {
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
                    while (i < {{iterationsPerFiber}}) {
                        value = increment();
                        i += 1;
                    }
                    ret value;
                }
                """)
        };

        foreach (var activeFiberCount in new[] { 1, 8 })
        {
            for (var repetition = 1; repetition <= repetitions; repetition++)
            {
                var fusionOrder = repetition % 2 == 0
                    ? new[] { false, true }
                    : new[] { true, false };
                foreach (var enableFusion in fusionOrder)
                {
                    WriteExecutionWorkloadResult(
                        "call_heavy_invocations",
                        callHeavySource,
                        activeFiberCount,
                        repetition,
                        callInvocationsPerFiber,
                        enableFusion
                    );

                    WriteExecutionWorkloadResult(
                        $"recursive_calls_depth_{recursiveDepth}",
                        recursiveSource,
                        activeFiberCount,
                        repetition,
                        (recursiveDepth + 1) * recursiveIterationsPerFiber,
                        enableFusion
                    );

                    foreach (var (workload, source) in executionWorkloads)
                    {
                        WriteExecutionWorkloadResult(
                            workload,
                            source,
                            activeFiberCount,
                            repetition,
                            iterationsPerFiber,
                            enableFusion
                        );
                    }

                    foreach (var (workload, source, localStoreCount) in eachLoopWorkloads)
                    {
                        WriteExecutionWorkloadResult(
                            workload,
                            source,
                            activeFiberCount,
                            repetition,
                            eachOuterIterations * eachValuesPerIteration,
                            enableFusion,
                            localStoreCount
                        );
                    }
                }
            }
        }

        foreach (var runnableFiberCount in new[] { 1, 8 })
        {
            foreach (var waitingFiberCount in new[] { 100, 1000 })
            {
                for (var repetition = 1; repetition <= repetitions; repetition++)
                {
                    WriteMixedAwaitResult(
                        runnableFiberCount,
                        waitingFiberCount,
                        repetition,
                        duration
                    );
                }
            }
        }

        string[] workloads = [
            "schedule_to_completion",
            "schedule_to_parent_completion"
        ];
            
        foreach (var workload in workloads)
        {
            for (var repetition = 1; repetition <= repetitions; repetition++)
            {
                WriteLatencyResult(workload, repetition, latencySamples);
            }
        }

        string[] modes =
        [
            "async_polling_reference",
            "async_notification",
            "sync_polling_reference",
            "sync_notification"
        ];
            
        foreach (var waitMode in modes)
        {
            for (var repetition = 1; repetition <= repetitions; repetition++)
            {
                await WriteCompletionWaitResult(
                    waitMode,
                    repetition,
                    latencySamples,
                    completionWaitIterations
                );
            }
        }

        return 0;
    }

    private static void WriteIdleResult(string state, int fiberCount, int repetition, TimeSpan duration)
    {
        var vm = new VirtualMachine();
        PrepareIdleFibers(vm, state, fiberCount);
        var schedulerThread = StartScheduler(vm);

        try
        {
            Thread.Sleep(TimeSpan.FromMilliseconds(250));

            using var process = Process.GetCurrentProcess();
            process.Refresh();
            var cpuStart = process.TotalProcessorTime;
            var allocationStart = GC.GetTotalAllocatedBytes();
            var wall = Stopwatch.StartNew();
            Thread.Sleep(duration);
            wall.Stop();
            process.Refresh();

            var cpu = process.TotalProcessorTime - cpuStart;
            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            var retainedManagedHeapBytes = MeasureRetainedManagedBytes();
            WriteRow(
                "idle_cpu",
                state,
                fiberCount,
                repetition,
                wall.Elapsed.TotalMilliseconds,
                cpu.TotalMilliseconds,
                cpu.TotalMilliseconds / wall.Elapsed.TotalMilliseconds * 100,
                allocatedBytes,
                null,
                null,
                null,
                retainedManagedHeapBytes
            );
        }
        finally
        {
            StopScheduler(vm, schedulerThread);
        }
    }

    private static void PrepareIdleFibers(VirtualMachine vm, string state, int fiberCount)
    {
        if (state == "paused")
        {
            for (var i = 0; i < fiberCount; i++)
            {
                var fiber = vm.Scheduler.CreateFiber(false);
                fiber.Resume();
                fiber.Yield();
            }

            return;
        }

        if (fiberCount == 0)
        {
            return;
        }

        var target = vm.Scheduler.CreateFiber(false);
        target.Resume();
        target.Yield();

        for (var i = 0; i < fiberCount; i++)
        {
            var fiber = vm.Scheduler.CreateFiber(false);
            fiber.WaitFor(target);
        }
    }

    private static void WriteActiveResult(int fiberCount, int repetition, int iterationsPerFiber)
    {
        var vm = new VirtualMachine();
        var compiler = new Compiler();
        
        var workChunk = compiler.Compile(
            $"fn work() {{ rw val i = 0; while (i < {iterationsPerFiber}) {{ i += 1; }} }}",
            "scheduler_active.vil"
        )["work"]!;
        
        var crashCount = 0;
        var fibers = new Fiber[fiberCount];

        for (var i = 0; i < fibers.Length; i++)
        {
            fibers[i] = CreatePausedFiber(
                vm, 
                (_, _) => Interlocked.Increment(ref crashCount)
            );
        }

        var warmupFiber = CreatePausedFiber(vm);
        var schedulerThread = StartScheduler(vm);

        try
        {
            warmupFiber.Schedule(workChunk, false);
            warmupFiber.Resume();
            WaitForFiberCount(vm, fiberCount + 1);
            if (crashCount != 0)
            {
                throw new InvalidOperationException($"{crashCount} warmup fibers crashed.");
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

            WaitForFiberCount(vm, 1);
            if (crashCount != 0)
            {
                throw new InvalidOperationException($"{crashCount} active fibers crashed.");
            }

            wall.Stop();
            process.Refresh();

            var cpu = process.TotalProcessorTime - cpuStart;
            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            var operations = (double)fiberCount * iterationsPerFiber;
            var retainedManagedHeapBytes = MeasureRetainedManagedBytes();
            
            WriteRow(
                "active_throughput",
                "loop_iterations",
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
            StopScheduler(vm, schedulerThread);
        }
    }

    private static void WriteExecutionWorkloadResult(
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
        WriteRow(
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
                $"Benchmark source initialization failed: {DescribeCrash(fiberCrash)}"
            );
        }
        crashCount = 0;
        fiberCrash = null;

        var fibers = new Fiber[fiberCount];

        for (var i = 0; i < fibers.Length; i++)
        {
            fibers[i] = CreatePausedFiber(vm, crashHandler);
            fibers[i].EnableExecutionPlanFusion = enableFusion;
        }

        var warmupFiber = CreatePausedFiber(vm, crashHandler);
        warmupFiber.EnableExecutionPlanFusion = enableFusion;
        var schedulerThread = StartScheduler(vm);

        try
        {
            warmupFiber.Schedule(workChunk, false);
            warmupFiber.Resume();
            WaitForFiberCount(vm, fiberCount + 1);
            if (crashCount != 0)
            {
                throw new InvalidOperationException(
                    $"{crashCount} warmup fibers crashed: {DescribeCrash(fiberCrash)}"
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

            WaitForFiberCount(vm, 1);
            if (crashCount != 0)
            {
                throw new InvalidOperationException(
                    $"{crashCount} active fibers crashed: {DescribeCrash(fiberCrash)}"
                );
            }

            wall.Stop();
            process.Refresh();

            var cpu = process.TotalProcessorTime - cpuStart;
            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            var operations = (double)fiberCount * operationsPerFiber;
            var retainedManagedHeapBytes = MeasureRetainedManagedBytes();

            WriteRow(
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
            StopScheduler(vm, schedulerThread);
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

    private static void WriteMixedAwaitResult(
        int runnableFiberCount,
        int waitingFiberCount,
        int repetition,
        TimeSpan duration)
    {
        var vm = new VirtualMachine();
        var compiler = new Compiler();
        var chunk = compiler.Compile(
            "fn work() { while (true) { } } fn parent() { } fn complete() { }",
            "scheduler_mixed_await.vil"
        );
        var runnableFibers = new Fiber[runnableFiberCount];

        for (var i = 0; i < runnableFibers.Length; i++)
        {
            runnableFibers[i] = CreatePausedFiber(vm);
            runnableFibers[i].Schedule(chunk["work"]!, false);
        }

        var target = CreatePausedFiber(vm);
        var waitingFibers = new Fiber[waitingFiberCount];

        for (var i = 0; i < waitingFibers.Length; i++)
        {
            waitingFibers[i] = CreatePausedFiber(vm);
            waitingFibers[i].Schedule(chunk["parent"]!, false);
            waitingFibers[i].WaitFor(target);
        }

        var schedulerThread = StartScheduler(vm);

        try
        {
            for (var i = 0; i < runnableFibers.Length; i++)
            {
                runnableFibers[i].Resume();
            }

            Thread.Sleep(TimeSpan.FromMilliseconds(250));

            var workload = $"runnable_{runnableFiberCount}_waiting_{waitingFiberCount}";
            using var process = Process.GetCurrentProcess();
            process.Refresh();
            var cpuStart = process.TotalProcessorTime;
            var allocationStart = GC.GetTotalAllocatedBytes(true);
            var wall = Stopwatch.StartNew();
            Thread.Sleep(duration);
            wall.Stop();
            process.Refresh();

            var cpu = process.TotalProcessorTime - cpuStart;
            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            WriteRow(
                "mixed_await_polling",
                workload,
                runnableFiberCount + waitingFiberCount + 1,
                repetition,
                wall.Elapsed.TotalMilliseconds,
                cpu.TotalMilliseconds,
                cpu.TotalMilliseconds / wall.Elapsed.TotalMilliseconds * 100,
                allocatedBytes,
                null,
                null,
                null
            );

            process.Refresh();
            var wakeCpuStart = process.TotalProcessorTime;
            var wakeAllocationStart = GC.GetTotalAllocatedBytes(true);
            var wakeStartedAt = Stopwatch.GetTimestamp();
            
            target.Schedule(chunk["complete"]!, false);
            target.Resume();
            
            if (!SpinWait.SpinUntil(
                    () => vm.Scheduler.Fibers.Count == runnableFiberCount + 1,
                    StartupTimeout
                ))
            {
                var registryStates = string.Join(
                    ",",
                    vm.Scheduler.Fibers.Entries.Select(entry => $"{entry.Key}:{entry.Value.State}")
                );
                throw new TimeoutException(
                    $"The mixed-await wake cycle stalled: target={target.State}, " +
                    $"waiter={waitingFibers[0].State}, dependencies={waitingFibers[0].WaitingFor.Count}, " +
                    $"runnable={runnableFibers[0].State}, registry={registryStates}."
                );
            }

            var wakeLatency = Stopwatch.GetElapsedTime(wakeStartedAt).TotalMicroseconds;
            process.Refresh();
            
            var wakeCpu = process.TotalProcessorTime - wakeCpuStart;
            var wakeAllocatedBytes = GC.GetTotalAllocatedBytes() - wakeAllocationStart;
            
            WriteRow(
                "mixed_await_wake_cycle",
                workload,
                runnableFiberCount + waitingFiberCount + 1,
                repetition,
                wakeLatency / 1000,
                wakeCpu.TotalMilliseconds,
                wakeCpu.TotalMilliseconds / (wakeLatency / 1000) * 100,
                wakeAllocatedBytes,
                null,
                wakeLatency,
                wakeLatency
            );
        }
        finally
        {
            StopScheduler(vm, schedulerThread);
        }
    }

    private static void WriteLatencyResult(string workload, int repetition, int sampleCount)
    {
        var vm = new VirtualMachine();
        
        var chunk = new Compiler().Compile(
            "fn work() { }", "scheduler_latency.vil"
        )["work"]!;
        
        var fiberCountPerSample = workload == "schedule_to_completion" ? 1 : 2;
        var baseFiberCount = 1 + fiberCountPerSample * sampleCount;
        var crashCount = 0;
        
        var fibers = new Fiber[sampleCount];
        var targets = workload == "schedule_to_completion" 
            ? null 
            : new Fiber[sampleCount];

        for (var i = 0; i < sampleCount; i++)
        {
            fibers[i] = CreatePausedFiber(
                vm, 
                (_, _) => Interlocked.Increment(ref crashCount)
            );

            if (targets != null)
            {
                targets[i] = CreatePausedFiber(vm);
                fibers[i].WaitFor(targets[i]);
            }
        }

        var warmupFiber = CreatePausedFiber(vm);
        var schedulerThread = StartScheduler(vm);
        var latencies = new double[sampleCount];

        try
        {
            warmupFiber.Schedule(chunk, false);
            warmupFiber.Resume();
            WaitForFiberCount(vm, baseFiberCount);
            
            if (crashCount != 0)
            {
                throw new InvalidOperationException($"{crashCount} warmup fibers crashed.");
            }

            var allocationStart = GC.GetTotalAllocatedBytes(true);
            var wall = Stopwatch.StartNew();

            for (var i = 0; i < sampleCount; i++)
            {
                var startedAt = Stopwatch.GetTimestamp();

                if (targets == null)
                {
                    fibers[i].Schedule(chunk, false);
                    fibers[i].Resume();
                }
                else
                {
                    targets[i].Schedule(chunk, false);
                    targets[i].Resume();
                }

                WaitForFiberCount(vm, baseFiberCount - fiberCountPerSample * (i + 1));
                latencies[i] = Stopwatch.GetElapsedTime(startedAt).TotalMicroseconds;
            }

            wall.Stop();
            if (crashCount != 0)
            {
                throw new InvalidOperationException($"{crashCount} latency workload fibers crashed.");
            }

            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            Array.Sort(latencies);
            
            WriteRow(
                "latency",
                workload,
                workload == "schedule_to_completion" ? 1 : 2,
                repetition,
                wall.Elapsed.TotalMilliseconds,
                null,
                null,
                allocatedBytes,
                sampleCount / wall.Elapsed.TotalSeconds,
                Percentile(latencies, 0.50),
                Percentile(latencies, 0.95)
            );
        }
        finally
        {
            StopScheduler(vm, schedulerThread);
        }
    }

    private static async Task WriteCompletionWaitResult(
        string waitMode,
        int repetition,
        int sampleCount,
        int iterationsPerFiber)
    {
        var vm = new VirtualMachine();
        
        var source = $"fn work() {{ rw val i = 0; while (i < {iterationsPerFiber}) {{ i += 1; }} }}";
        var chunk = new Compiler().Compile(source, "scheduler_completion_wait.vil")["work"]!;
        var warmupFiber = CreatePausedFiber(vm);
        var schedulerThread = StartScheduler(vm);
        var latencies = new double[sampleCount];

        try
        {
            warmupFiber.Schedule(chunk, false);
            warmupFiber.Resume();
            await WaitForCompletion(warmupFiber, waitMode);

            var allocationStart = GC.GetTotalAllocatedBytes(true);
            var wall = Stopwatch.StartNew();

            for (var i = 0; i < sampleCount; i++)
            {
                var fiber = vm.Scheduler.CreateFiber(false);
                var startedAt = Stopwatch.GetTimestamp();
                
                fiber.Schedule(chunk);
                await WaitForCompletion(fiber, waitMode);
                latencies[i] = Stopwatch.GetElapsedTime(startedAt).TotalMicroseconds;
            }

            wall.Stop();
            var allocatedBytes = GC.GetTotalAllocatedBytes() - allocationStart;
            Array.Sort(latencies);
            
            WriteRow(
                "completion_wait",
                waitMode,
                1,
                repetition,
                wall.Elapsed.TotalMilliseconds,
                null,
                null,
                allocatedBytes,
                sampleCount / wall.Elapsed.TotalSeconds,
                Percentile(latencies, 0.50),
                Percentile(latencies, 0.95)
            );
        }
        finally
        {
            StopScheduler(vm, schedulerThread);
        }
    }

    private static Task WaitForCompletion(Fiber fiber, string waitMode)
    {
        var isAsync = waitMode.StartsWith(
            "async_",
            StringComparison.Ordinal
        );
        
        var useNotification = waitMode.EndsWith(
            "notification",
            StringComparison.Ordinal
        );

        if (isAsync)
        {
            return useNotification
                ? fiber.BlockUntilFinishedAsync()
                : WaitForCompletionByPollingAsync(fiber);
        }

        if (useNotification)
        {
            fiber.BlockUntilFinished();
        }
        else
        {
            WaitForCompletionByPolling(fiber);
        }

        return Task.CompletedTask;
    }

    private static async Task WaitForCompletionByPollingAsync(Fiber fiber)
    {
        while (fiber.State != FiberState.Finished && fiber.State != FiberState.Crashed)
        {
            await Task.Delay(1);
        }
    }

    private static void WaitForCompletionByPolling(Fiber fiber)
    {
        while (fiber.State != FiberState.Finished && fiber.State != FiberState.Crashed)
        {
            Thread.Sleep(1);
        }
    }

    private static Thread StartScheduler(VirtualMachine vm)
    {
        var thread = new Thread(vm.Scheduler.Run)
        {
            IsBackground = true,
            Name = "Scheduler benchmark"
        };
        thread.Start();

        if (!SpinWait.SpinUntil(() => vm.Scheduler.IsRunning, StartupTimeout))
        {
            vm.Scheduler.Stop();
            thread.Join(StartupTimeout);
            throw new TimeoutException("The scheduler did not start.");
        }

        return thread;
    }

    private static void StopScheduler(VirtualMachine vm, Thread thread)
    {
        vm.Scheduler.Stop();

        if (!thread.Join(StartupTimeout))
        {
            throw new TimeoutException("The scheduler did not stop.");
        }
    }

    private static Fiber CreatePausedFiber(VirtualMachine vm, FiberCrashHandler? crashHandler = null)
    {
        var fiber = vm.Scheduler.CreateFiber(false, crashHandler);
        fiber.ProcessingBatchQuantum = _processingBatchQuantum;
        fiber.Resume();
        fiber.Yield();
        
        return fiber;
    }

    private static void WaitForFiberCount(VirtualMachine vm, int expectedCount)
    {
        if (!SpinWait.SpinUntil(() => vm.Scheduler.Fibers.Count == expectedCount, StartupTimeout))
        {
            throw new TimeoutException($"The registry did not reach {expectedCount} fibers.");
        }
    }

    private static string DescribeCrash(Exception? exception)
    {
        if (exception is not UserUnhandledExceptionException userException)
        {
            return exception?.ToString() ?? "<unknown>";
        }

        var exceptionValue = userException.EvilExceptionObject;
        
        var exceptionMessage = exceptionValue.NativeObject switch
        {
            Error error => error.Message ?? "<no message>",
            string message => message,
            _ => "<unknown>"
        };
        
        var frameNames = userException.EvilStackTrace
            .OfType<ScriptStackFrame>()
            .Select(frame => frame.Chunk.Name);

        return $"{exceptionValue.Type}: {exceptionMessage}; " +
               $"stack=[{string.Join(", ", frameNames)}]";
    }

    private static double Percentile(double[] sortedValues, double percentile)
    {
        var index = (int)Math.Ceiling(percentile * sortedValues.Length) - 1;
        return sortedValues[Math.Clamp(index, 0, sortedValues.Length - 1)];
    }

    private static void WriteRow(
        string metric,
        string workload,
        int fiberCount,
        int repetition,
        double wallMilliseconds,
        double? cpuMilliseconds,
        double? cpuPercent,
        long allocatedBytes,
        double? operationsPerSecond,
        double? p50Microseconds,
        double? p95Microseconds,
        long? retainedManagedHeapBytes = null)
    {
        Console.WriteLine(string.Join(",",
            metric,
            workload,
            fiberCount.ToString(CultureInfo.InvariantCulture),
            repetition.ToString(CultureInfo.InvariantCulture),
            Format(wallMilliseconds),
            Format(cpuMilliseconds),
            Format(cpuPercent),
            allocatedBytes.ToString(CultureInfo.InvariantCulture),
            Format(operationsPerSecond),
            Format(p50Microseconds),
            Format(p95Microseconds),
            retainedManagedHeapBytes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty
        ));
    }

    private static long MeasureRetainedManagedBytes()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        
        return GC.GetTotalMemory(true);
    }

    private static string Format(double? value)
        => value?.ToString("F3", CultureInfo.InvariantCulture) ?? string.Empty;
}