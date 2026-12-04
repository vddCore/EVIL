namespace EVIL.SVM.LSP;

using System;
using System.Threading.Tasks;
using EVIL.SVM.LanguageServer;

internal class Program
{
    public static async Task Main(string[] args)
        => await EvilLanguageServer.RunAsync(
            Console.OpenStandardInput(),
            Console.OpenStandardOutput()
        );
}