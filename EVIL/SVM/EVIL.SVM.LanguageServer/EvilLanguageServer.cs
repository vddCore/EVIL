namespace EVIL.SVM.LanguageServer;

using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniSharp.Extensions.LanguageServer.Server;

public static class EvilLanguageServer
{
    public static async Task RunAsync(Stream input, Stream output)
    {
        var server = await LanguageServer.From(options => options
            .WithInput(input)
            .WithOutput(output)
            .WithServices(ConfigureServices)
            .WithHandler<EvilTextDocumentSyncHandler>());

        await server.WaitForExit;
    }

    internal static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<EvilDocumentStore>();
        services.AddSingleton<DocumentDiagnosticsService>();
    }
}