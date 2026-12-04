namespace EVIL.SVM.LanguageServer;

using System.IO;
using System.Threading.Tasks;
using OmniSharp.Extensions.LanguageServer.Server;

public static class EvilLanguageServer
{
    public static async Task RunAsync(Stream input, Stream output)
    {
        var server = await LanguageServer.From(options => options
            .WithInput(input)
            .WithOutput(output)
            .WithHandler<EvilTextDocumentSyncHandler>());

        await server.WaitForExit;
    }
}