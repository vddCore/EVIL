namespace EVIL.Assessment.Tests.SVM.FE;

using System;
using System.IO;
using System.Threading.Tasks;
using EVIL.SVM.FE;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class FrontEndReplTests
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task Run_WithNoScript_EntersRepl(bool useReplOption)
    {
        var originalInput = Console.In;
        var originalOutput = Console.Out;
        using var input = new StringReader(string.Empty);
        using var output = new StringWriter();

        try
        {
            Console.SetIn(input);
            Console.SetOut(output);
            await new EvmFrontEnd().Run(useReplOption ? ["--repl"] : []);
        }
        finally
        {
            Console.SetIn(originalInput);
            Console.SetOut(originalOutput);
        }

        output.ToString().ShouldContain(">>> ");
    }

    [Test]
    public async Task Run_WithScriptFile_ExecutesWithoutStartingRepl()
    {
        var originalInput = Console.In;
        var originalOutput = Console.Out;
        var scriptPath = Path.Combine(Path.GetTempPath(), $"evil-{Guid.NewGuid():N}.vil");
        await File.WriteAllTextAsync(scriptPath, "result = 42;");
        using var input = new StringReader(string.Empty);
        using var output = new StringWriter();

        try
        {
            Console.SetIn(input);
            Console.SetOut(output);
            await new EvmFrontEnd().Run([scriptPath]);
        }
        finally
        {
            Console.SetIn(originalInput);
            Console.SetOut(originalOutput);
            File.Delete(scriptPath);
        }

        output.ToString().ShouldNotContain(">>> ");
    }
}