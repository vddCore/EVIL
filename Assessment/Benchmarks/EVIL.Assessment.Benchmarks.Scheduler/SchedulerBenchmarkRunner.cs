namespace EVIL.Assessment.Benchmarks.Scheduler;

using System.Threading.Tasks;

internal sealed class SchedulerBenchmarkRunner
{
    private readonly SchedulerBenchmarkOptions _options;

    public SchedulerBenchmarkRunner(SchedulerBenchmarkOptions options)
    {
        _options = options;
    }

    public async Task RunAsync()
    {
        new IdleAndActiveBenchmarks(_options).Run();
        new ExecutionBenchmarks(_options).Run();
        new MixedAwaitBenchmarks(_options).Run();
        new SchedulerLatencyBenchmarks(_options).Run();
        await new CompletionWaitBenchmarks(_options).RunAsync();
    }
}