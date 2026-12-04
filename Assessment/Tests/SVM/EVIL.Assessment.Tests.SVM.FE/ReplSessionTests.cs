namespace EVIL.Assessment.Tests.SVM.FE;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EVIL.SVM.FE;
using EVIL.SVM.FE.REPL;
using EVIL.SVM.FE.REPL.SyntaxHighlighting;
using Shouldly;

[TestFixture]
public class ReplSessionTests
{
    [Test]
    public async Task RunAsync_WithEmptyInput_ShowsPromptAndExitsOnEof()
    {
        using var input = new StringReader(string.Empty);
        using var output = new StringWriter();

        await new ReplSession(input, output).RunAsync();

        output.ToString().ShouldContain(">>> ");
    }

    [Test]
    public async Task RunAsync_WithFirstSubmission_ExecutesAndEchoesResult()
    {
        using var input = new StringReader("6 * 7;\n");
        using var output = new StringWriter();

        await new ReplSession(input, output).RunAsync();

        output.ToString().ShouldContain("42");
    }

    [Test]
    public async Task RunAsync_WhileEditing_HighlightsSyntaxAndInterpolatedExpressions()
    {
        const string source = "6 * 7;";
        var keys = new Queue<ConsoleKeyInfo>(source
            .Select(Character)
            .Append(Special(ConsoleKey.Enter))
            .Append(new ConsoleKeyInfo('\u0004', ConsoleKey.D, false, false, true)));
        using var output = new StringWriter();

        await new ReplSession(TextReader.Null, output, readKey: keys.Dequeue).RunAsync();

        output.ToString().ShouldContain("\u001b[36m6");
        output.ToString().ShouldContain("42");
    }


    [Test]
    public async Task RunAsync_AcrossSubmissions_PreservesBindingsAndEchoesExpressions()
    {
        using var input = new StringReader("rw val total = 40;\ntotal + 2;\n");
        using var output = new StringWriter();

        await new ReplSession(input, output).RunAsync();

        output.ToString().ShouldContain(">>> ");
        output.ToString().ShouldContain("42");
        output.ToString().ShouldNotContain("nil");
    }

    [Test]
    public async Task RunAsync_WithIncompleteBlock_ContinuesAfterClosingDelimiter()
    {
        using var input = new StringReader("fn answer() {\n  ret 42;\n}\nanswer();\n");
        using var output = new StringWriter();

        await new ReplSession(input, output).RunAsync();

        output.ToString().ShouldContain("... ");
        output.ToString().ShouldContain("42");
    }

    [Test]
    public async Task RunAsync_WithSyntaxAndRuntimeErrors_ContinuesAcceptingInput()
    {
        using var input = new StringReader("val = 1;\n§;\nthrow \"broken\";\n7;\n");
        using var output = new StringWriter();

        await new ReplSession(input, output).RunAsync();

        output.ToString().ShouldContain("Syntax error:");
        output.ToString().ShouldContain("Runtime error:");
        output.ToString().ShouldContain("7");
        output.ToString().ShouldNotContain("<repl>(");
    }

    [Test]
    public async Task RunAsync_WithEofDuringIncompleteInput_ExitsWithoutError()
    {
        using var input = new StringReader("fn unfinished() {");
        using var output = new StringWriter();

        await new ReplSession(input, output).RunAsync();

        output.ToString().ShouldContain("... ");
        output.ToString().ShouldNotContain("Syntax error:");
    }

    [Test]
    public async Task RunAsync_WithEditedInput_ResubmitsFromHistory()
    {
        using var output = new StringWriter();
        var keys = new Queue<ConsoleKeyInfo>([
            Character('6'),
            Character('*'),
            Character('7'),
            Character(';'),
            Special(ConsoleKey.LeftArrow),
            Special(ConsoleKey.LeftArrow),
            Character('2'),
            Special(ConsoleKey.Enter),
            Special(ConsoleKey.UpArrow),
            Special(ConsoleKey.Enter),
            new ConsoleKeyInfo('\u0004', ConsoleKey.D, false, false, true)
        ]);

        await new ReplSession(TextReader.Null, output, readKey: keys.Dequeue).RunAsync();

        output.ToString().Split(Environment.NewLine).Count(line => line == "162").ShouldBe(2);
    }


    private static ConsoleKeyInfo Character(char character)
    {
        return new ConsoleKeyInfo(character, ConsoleKey.NoName, false, false, false);
    }

    private static ConsoleKeyInfo Special(ConsoleKey key)
    {
        return new ConsoleKeyInfo('\0', key, false, false, false);
    }
}