namespace EVIL.Assessment.Benchmarks.Scheduler;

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

        var options = SchedulerBenchmarkOptions.Parse(args);
        BenchmarkResultWriter.WriteMetadata(options);
        BenchmarkResultWriter.WriteHeader();
        await new SchedulerBenchmarkRunner(options).RunAsync();

        return 0;
    }
}