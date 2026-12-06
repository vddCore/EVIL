namespace EVIL.Assessment.Benchmarks.Scheduler;

using System;
using System.Linq;
using System.Threading.Tasks;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.FirstOrDefault() == "protected-regions")
        {
            return ProtectedRegionBenchmarks.Run([..args.Skip(1)]);
        }

        if (args.FirstOrDefault() == "execution")
        {
            var workloadFilter = args.ElementAtOrDefault(1)
                ?? throw new ArgumentException("An execution workload name is required.");
            var executionOptions = SchedulerBenchmarkOptions.Parse([..args.Skip(2)]);
            BenchmarkResultWriter.WriteMetadata(executionOptions);
            BenchmarkResultWriter.WriteHeader();
            new ExecutionBenchmarks(executionOptions).Run(workloadFilter);
            return 0;
        }

        var options = SchedulerBenchmarkOptions.Parse(args);
        BenchmarkResultWriter.WriteMetadata(options);
        BenchmarkResultWriter.WriteHeader();
        await new SchedulerBenchmarkRunner(options).RunAsync();

        return 0;
    }
}