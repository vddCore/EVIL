namespace EVIL.SVM.FE.LanguageServer;

using System;
using System.Threading.Tasks;
using OmniSharp.Extensions.LanguageServer.Server;

public static class EvilLanguageServer
{
    public static async Task RunAsync()
    {
        var server = await LanguageServer.From(options => options
            .WithInput(Console.OpenStandardInput())
            .WithOutput(Console.OpenStandardOutput())
            .WithHandler<EvilTextDocumentSyncHandler>());

        await server.WaitForExit;
    }
}