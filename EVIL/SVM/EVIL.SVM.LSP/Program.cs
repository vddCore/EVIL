namespace EVIL.SVM.LSP;

using System;
using System.IO;
using System.Threading.Tasks;
using EVIL.SVM.LanguageServer;

internal class Program
{
    public static async Task Main(string[] args)
    {
        var globalsPath = Path.Combine(
            AppContext.BaseDirectory,
            "config",
            "lsp",
            "globals.json"
        );
        var builtInSymbols = LspGlobalsConfiguration.Load(globalsPath);

        await EvilLanguageServer.RunAsync(
            Console.OpenStandardInput(),
            Console.OpenStandardOutput(),
            builtInSymbols
        );
    }
}