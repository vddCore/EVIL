namespace EVIL.SVM.LanguageServer;

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniSharp.Extensions.LanguageServer.Server;

public static class EvilLanguageServer
{
    public static async Task RunAsync(
        Stream input,
        Stream output,
        IReadOnlyList<string>? builtInSymbols = null)
    {
        var server = await LanguageServer.From(options => options
            .WithInput(input)
            .WithOutput(output)
            .WithServices(services => ConfigureServices(services, builtInSymbols))
            .WithHandler<EvilTextDocumentSyncHandler>());

        await server.WaitForExit;
    }

    internal static void ConfigureServices(IServiceCollection services)
        => ConfigureServices(services, null);

    internal static void ConfigureServices(
        IServiceCollection services,
        IReadOnlyList<string>? builtInSymbols)
    {
        services.AddSingleton<EvilDocumentStore>();
        services.AddSingleton(provider => new DocumentDiagnosticsService(
            provider.GetRequiredService<EvilDocumentStore>(),
            builtInSymbols
        ));
    }
}