namespace EVIL.Assessment.Tests.SVM.Debugger;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using EVIL.Core.Diagnostics;
using EVIL.SVM.Debugger;
using EVIL.SVM.Debugger.Dap;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.Assessment.Tests.SVM.Debugger.Utilities;
using NUnit.Framework;
using Shouldly;

using VM.VIK.Collections;
using VM.VIK.TypeSystem;

public abstract class DapServerTestBase
{
    protected static (VirtualMachine VM, DebuggerSession Session, Chunk RootChunk) CreateTestContext(
        string source, 
        string fileName = "test.vil")
    {
        var (vm, _, compiler) = DebuggerTestEnvironment.Create();
        var chunk = compiler.Compile(source, fileName);
        var session = new DebuggerSession(vm);

        return (vm, session, chunk);
    }

    protected static void WriteDapRequest(Stream stream, string command, object? arguments = null, int seq = 1)
    {
        var reqObj = new
        {
            seq,
            type = "request",
            command,
            arguments
        };
        var json = JsonSerializer.Serialize(reqObj);
        var bytes = Encoding.UTF8.GetBytes(json);
        var header = $"Content-Length: {bytes.Length}\r\n\r\n";
        var headerBytes = Encoding.UTF8.GetBytes(header);

        stream.Write(headerBytes);
        stream.Write(bytes);
    }

    protected static async Task<JsonElement> SendDapRequestAsync(
        DapServer server,
        MemoryStream inStream,
        MemoryStream outStream,
        string command,
        object? arguments,
        int seq)
    {
        var requestStart = inStream.Length;
        inStream.Position = requestStart;
        
        WriteDapRequest(inStream, command, arguments, seq);
        
        inStream.Position = requestStart;
        
        await server.RunAsync();

        return ReadAllDapMessages(outStream)
            .Last(message => message.TryGetProperty("request_seq", out var requestSeq) && requestSeq.GetInt32() == seq)
            .Clone();
    }

    protected static JsonElement FindVariable(JsonElement variables, string name)
        => variables.EnumerateArray()
                    .FirstOrDefault(variable => variable.GetProperty("name").GetString() == name) 
                     is { ValueKind: not JsonValueKind.Undefined } match
            ? match
            : throw new InvalidOperationException($"Variable '{name}' was not found in {variables.GetRawText()}.");

    protected static List<JsonElement> ReadAllDapMessages(MemoryStream stream)
    {
        using var snapshot = new MemoryStream(stream.ToArray());
        var reader = new StreamReader(snapshot, Encoding.UTF8);
        var results = new List<JsonElement>();

        while (true)
        {
            var line = reader.ReadLine();
            
            if (line == null)
            {
                break;
            }
            
            if (!line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var len = int.Parse(line.Split(':')[1].Trim());
            reader.ReadLine(); // blank line separator

            var buffer = new char[len];
            var read = 0;
            while (read < len)
            {
                var n = reader.Read(buffer, read, len - read);
                
                if (n == 0)
                {
                    break;
                }
                
                read += n;
            }

            if (read < len)
            {
                break;
            }

            var json = new string(buffer, 0, read);
            results.Add(JsonDocument.Parse(json).RootElement);
        }

        return results;
    }

    protected static async Task<JsonElement> WaitForDapEventAsync(
        MemoryStream stream,
        string eventName,
        int occurrence = 1)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!timeout.IsCancellationRequested)
        {
            var snapshot = new MemoryStream(stream.ToArray());
            var message = ReadAllDapMessages(snapshot)
                .Where(candidate => candidate.TryGetProperty("event", out var eventValue)
                    && eventValue.GetString() == eventName)
                .Skip(occurrence - 1)
                .FirstOrDefault();
            
            if (message.ValueKind != JsonValueKind.Undefined)
            {
                return message.Clone();
            }

            try
            {
                await Task.Delay(10, timeout.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        throw new TimeoutException($"Timed out waiting for DAP event '{eventName}'.");
    }

}

[TestFixture]
public partial class DapServerInspectionTests : DapServerTestBase
{
    [Test]
    public async Task Launch_WithStopOnEntry_ExposesGlobalTableToRootEvaluation()
    {
        var programPath = Path.Combine(
            TestContext.CurrentContext.WorkDirectory,
            $"dap_global_table_{Guid.NewGuid():N}.vil");
        
        await File.WriteAllTextAsync(programPath, "val marker = 42;");

        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        WriteDapRequest(inStream, "initialize", new { adapterID = "evil-debug" });
        WriteDapRequest(inStream, "launch", new { program = programPath, stopOnEntry = true }, seq: 2);
        WriteDapRequest(inStream, "configurationDone", new { }, seq: 3);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream);
        var threadId = 0;

        try
        {
            await server.RunAsync();

            var stopped = await WaitForDapEventAsync(outStream, "stopped");
            stopped.GetProperty("body").GetProperty("reason").GetString().ShouldBe("entry");
            threadId = stopped.GetProperty("body").GetProperty("threadId").GetInt32();

            var stackTrace = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "stackTrace",
                new { threadId },
                4
            );
            
            var topFrame = stackTrace.GetProperty("body").GetProperty("stackFrames")[0];
            topFrame.GetProperty("source").GetProperty("path").GetString().ShouldBe(programPath);
            topFrame.GetProperty("line").GetInt32().ShouldBe(1);
            
            var frameId = topFrame
                .GetProperty("id")
                .GetInt32();

            var repeatedStackTrace = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "stackTrace",
                new { threadId },
                5
            );
            
            repeatedStackTrace.GetProperty("body").GetProperty("stackFrames")[0]
                .GetProperty("id")
                .GetInt32()
                .ShouldBe(frameId);

            var evaluate = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "evaluate",
                new { expression = "_G", frameId, context = "repl" },
                6
            );

            evaluate.GetProperty("success").GetBoolean().ShouldBeTrue();
            evaluate.GetProperty("body").GetProperty("type").GetString().ShouldBe("Table");
            evaluate.GetProperty("body").GetProperty("variablesReference").GetInt32().ShouldBeGreaterThan(0);
        }
        finally
        {
            if (threadId != 0)
            {
                await SendDapRequestAsync(
                    server,
                    inStream,
                    outStream,
                    "continue",
                    new { threadId },
                    7
                );
                await WaitForDapEventAsync(outStream, "continued");
                await WaitForDapEventAsync(outStream, "terminated");
            }

            File.Delete(programPath);
        }

        var events = ReadAllDapMessages(outStream)
            .Where(message => message.TryGetProperty("event", out _))
            .ToArray();
        
        events.Count(message => message.GetProperty("event").GetString() == "stopped")
            .ShouldBe(1);
        
        events.Count(message => message.GetProperty("event").GetString() == "continued")
            .ShouldBe(1);
    }

}

[TestFixture]
public partial class DapProtocolTests : DapServerTestBase
{
    [Test]
    public void RegisterHandlers_WithAttributedHandlers_RegistersAllCommands()
    {
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();
        var connection = new DapProtocolConnection(inStream, outStream);
        var dispatcher = new DapRequestDispatcher(connection);

        dispatcher.RegisteredCommands
            .OrderBy(command => command)
            .ToArray()
            .ShouldBe(new[]
            {
                "configurationDone",
                "continue",
                "disassemble",
                "disconnect",
                "evaluate",
                "evil/disassembleProgram",
                "exceptionInfo",
                "initialize",
                "launch",
                "next",
                "pause",
                "scopes",
                "setBreakpoints",
                "setInstructionBreakpoints",
                "setVariable",
                "source",
                "stackTrace",
                "stepIn",
                "stepOut",
                "threads",
                "variables"
            });
    }

    [Test]
    public async Task Run_WithUnknownUtf8Command_ReturnsUnsupportedResponseAndContinues()
    {
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        var unknownRequest = Encoding.UTF8.GetBytes(
            "{\"seq\":1,\"type\":\"request\",\"command\":\"unknown\",\"arguments\":{\"value\":\"café🙂\"}}"
        );
        var unknownHeader = Encoding.UTF8.GetBytes(
            $"Content-Length: {unknownRequest.Length}\r\n\r\n"
        );
        inStream.Write(unknownHeader);
        inStream.Write(unknownRequest);
        WriteDapRequest(inStream, "initialize", new { adapterID = "evil-debug" }, seq: 2);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream);
        await server.RunAsync();

        var messages = ReadAllDapMessages(outStream);
        messages.Count.ShouldBe(2);
        messages[0].GetProperty("request_seq").GetInt32().ShouldBe(1);
        messages[0].GetProperty("success").GetBoolean().ShouldBeFalse();
        messages[0].GetProperty("message").GetString().ShouldBe("Command 'unknown' is not supported.");
        messages[1].GetProperty("request_seq").GetInt32().ShouldBe(2);
        messages[1].GetProperty("success").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Run_WithMissingUseImport_ReportsImportingSourceFrame()
    {
        var programPath = Path.Combine(
            TestContext.CurrentContext.WorkDirectory,
            $"dap_missing_import_{Guid.NewGuid():N}.vil");
        await File.WriteAllTextAsync(programPath, "use \"missing_module\" as missing;");

        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();
        WriteDapRequest(inStream, "initialize", new { adapterID = "evil-debug" });
        WriteDapRequest(inStream, "launch", new { program = programPath }, seq: 2);
        WriteDapRequest(inStream, "configurationDone", new { }, seq: 3);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream);

        try
        {
            await server.RunAsync();

            var stopped = await WaitForDapEventAsync(outStream, "stopped");
            var threadId = stopped.GetProperty("body").GetProperty("threadId").GetInt32();
            var stackTrace = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "stackTrace",
                new { threadId },
                4);
            var stackFrames = stackTrace.GetProperty("body").GetProperty("stackFrames")
                .EnumerateArray()
                .ToArray();
            stackFrames.ShouldContain(frame =>
                frame.GetProperty("source").GetProperty("path").GetString() == programPath
            );
        }
        finally
        {
            await SendDapRequestAsync(server, inStream, outStream, "disconnect", new { }, 6);
            File.Delete(programPath);
        }
    }

}

[TestFixture]
public partial class DapServerLifecycleTests : DapServerTestBase
{
    [Test]
    public async Task Launch_WithSequentialPrograms_ReplacesChunkIndexes()
    {
        var firstProgramPath = Path.Combine(
            TestContext.CurrentContext.WorkDirectory,
            $"dap_chunk_indexes_first_{Guid.NewGuid():N}.vil");
        var secondProgramPath = Path.Combine(
            TestContext.CurrentContext.WorkDirectory,
            $"dap_chunk_indexes_second_{Guid.NewGuid():N}.vil");
        await File.WriteAllTextAsync(
            firstProgramPath,
            "fn oldFunction() { val oldValue = 1; } oldFunction();");
        await File.WriteAllTextAsync(
            secondProgramPath,
            "fn newFunction() { val newValue = 2; } newFunction();");

        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();
        var server = new DapServer(inStream, outStream);

        try
        {
            await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "initialize",
                new { adapterID = "evil-debug" },
                1);
            await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "launch",
                new { program = firstProgramPath },
                2);
            await SendDapRequestAsync(server, inStream, outStream, "configurationDone", new { }, 3);
            await WaitForDapEventAsync(outStream, "terminated");

            var oldChunk = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "disassemble",
                new { memoryReference = "oldFunction", instructionCount = 10 },
                4);
            oldChunk.GetProperty("success").GetBoolean().ShouldBeTrue();
            var oldChunkAddress = oldChunk.GetProperty("body")
                .GetProperty("instructions")[0]
                .GetProperty("address")
                .GetString();
            (Convert.ToUInt64(oldChunkAddress![2..], 16) >> 32).ShouldBe(1UL);

            await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "launch",
                new { program = secondProgramPath },
                5);
            await SendDapRequestAsync(server, inStream, outStream, "configurationDone", new { }, 6);
            await WaitForDapEventAsync(outStream, "terminated", occurrence: 2);

            var staleChunk = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "disassemble",
                new { memoryReference = "oldFunction", instructionCount = 10 },
                7);
            staleChunk.GetProperty("success").GetBoolean().ShouldBeFalse();

            var currentChunk = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "disassemble",
                new { memoryReference = "newFunction", instructionCount = 10 },
                8);
            currentChunk.GetProperty("success").GetBoolean().ShouldBeTrue();
            var currentChunkAddress = currentChunk.GetProperty("body")
                .GetProperty("instructions")[0]
                .GetProperty("address")
                .GetString();
            (Convert.ToUInt64(currentChunkAddress![2..], 16) >> 32).ShouldBe(1UL);

            var currentRoot = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "disassemble",
                new { memoryReference = "0:0", instructionCount = 1 },
                9);
            currentRoot.GetProperty("success").GetBoolean().ShouldBeTrue();

            var programDisassembly = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "evil/disassembleProgram",
                new { },
                10);
            programDisassembly.GetProperty("success").GetBoolean().ShouldBeTrue();
            var instructions = programDisassembly.GetProperty("body")
                .GetProperty("instructions")
                .EnumerateArray()
                .ToArray();
            var chunkIds = instructions
                .Select(instruction =>
                {
                    var address = instruction.GetProperty("address").GetString()!;
                    return Convert.ToUInt64(address.Substring(2), 16) >> 32;
                })
                .ToArray();
            chunkIds.ShouldContain(0UL);
            chunkIds.ShouldContain(chunkId => chunkId > 0);
            var childChunkNames = instructions
                .Select(instruction =>
                {
                    var address = instruction.GetProperty("address").GetString()!;
                    var chunkId = Convert.ToUInt64(address.Substring(2), 16) >> 32;
                    return chunkId > 0 && instruction.TryGetProperty("chunkName", out var name)
                        ? name.GetString()
                        : null;
                })
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .ToArray();
            childChunkNames.Length.ShouldBeGreaterThan(0);
        }
        finally
        {
            await SendDapRequestAsync(server, inStream, outStream, "disconnect", new { }, 11);
            File.Delete(firstProgramPath);
            File.Delete(secondProgramPath);
        }
    }

}

[TestFixture]
public partial class DapBreakpointTests : DapServerTestBase
{
    [Test]
    public async Task Launch_BeforeConfigurationDone_BindsBreakpointsBeforeExecution()
    {
        var programPath = Path.Combine(
            TestContext.CurrentContext.WorkDirectory,
            $"dap_configuration_gate_{Guid.NewGuid():N}.vil");
        await File.WriteAllTextAsync(programPath, "io.println(\"dap_before_configuration\");");

        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();
        var server = new DapServer(inStream, outStream);
        var threadId = 0;
        var continued = false;

        try
        {
            var initialize = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "initialize",
                new { adapterID = "evil-debug" },
                1);
            initialize.GetProperty("success").GetBoolean().ShouldBeTrue();
            ReadAllDapMessages(outStream).Any(message =>
                message.TryGetProperty("event", out var eventName)
                && eventName.GetString() == "initialized").ShouldBeFalse();

            var launch = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "launch",
                new { program = programPath, stopOnEntry = false },
                2);
            launch.GetProperty("success").GetBoolean().ShouldBeTrue();

            await Task.Delay(50);
            var messagesBeforeConfiguration = ReadAllDapMessages(outStream);
            var launchResponseIndex = messagesBeforeConfiguration.FindIndex(message =>
                message.TryGetProperty("command", out var command)
                && command.GetString() == "launch");
            var initializedEventIndex = messagesBeforeConfiguration.FindIndex(message =>
                message.TryGetProperty("event", out var eventName)
                && eventName.GetString() == "initialized");
            initializedEventIndex.ShouldBeGreaterThan(launchResponseIndex);
            messagesBeforeConfiguration.Any(message =>
                message.TryGetProperty("event", out var eventName)
                && eventName.GetString() is "stopped" or "terminated" or "output").ShouldBeFalse();

            var breakpointResponse = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "setBreakpoints",
                new
                {
                    source = new { name = Path.GetFileName(programPath), path = programPath },
                    breakpoints = new[] { new { line = 1 } }
                },
                3);
            var breakpoint = breakpointResponse.GetProperty("body").GetProperty("breakpoints")[0];
            breakpoint.GetProperty("verified").GetBoolean().ShouldBeTrue();

            await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "configurationDone",
                new { },
                4);

            var stopped = await WaitForDapEventAsync(outStream, "stopped");
            stopped.GetProperty("body").GetProperty("reason").GetString().ShouldBe("breakpoint");
            threadId = stopped.GetProperty("body").GetProperty("threadId").GetInt32();

            var stackTrace = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "stackTrace",
                new { threadId },
                5);
            var topFrame = stackTrace.GetProperty("body").GetProperty("stackFrames")[0];
            topFrame.GetProperty("source").GetProperty("path").GetString().ShouldBe(programPath);
            topFrame.GetProperty("line").GetInt32().ShouldBe(1);

            ReadAllDapMessages(outStream).Any(message =>
                message.TryGetProperty("event", out var eventName)
                && eventName.GetString() == "output"
                && message.GetProperty("body").GetProperty("output").GetString()!
                    .Contains("dap_before_configuration", StringComparison.Ordinal)).ShouldBeFalse();

            await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "continue",
                new { threadId },
                6);
            continued = true;
            await WaitForDapEventAsync(outStream, "continued");
            await WaitForDapEventAsync(outStream, "terminated");

            var events = ReadAllDapMessages(outStream)
                .Where(message => message.TryGetProperty("event", out _))
                .ToArray();
            events.Count(message => message.GetProperty("event").GetString() == "stopped")
                .ShouldBe(1);
            events.Count(message => message.GetProperty("event").GetString() == "continued")
                .ShouldBe(1);
        }
        finally
        {
            if (!continued)
            {
                await SendDapRequestAsync(
                    server,
                    inStream,
                    outStream,
                    "disconnect",
                    new { },
                    7);
            }

            File.Delete(programPath);
        }
    }

}

public partial class DapServerLifecycleTests
{
    [Test]
    public async Task Disconnect_BeforeConfigurationDone_ReleasesLaunchTask()
    {
        var originalConsoleOut = Console.Out;
        var originalConsoleError = Console.Error;
        var programPath = Path.Combine(
            TestContext.CurrentContext.WorkDirectory,
            $"dap_disconnect_before_configuration_{Guid.NewGuid():N}.vil");
        await File.WriteAllTextAsync(programPath, "io.println(\"should_not_run\");");

        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();
        var server = new DapServer(inStream, outStream);
        var disconnected = false;

        try
        {
            WriteDapRequest(inStream, "initialize", new { adapterID = "evil-debug" });
            WriteDapRequest(inStream, "launch", new { program = programPath }, seq: 2);
            inStream.Position = 0;
            await server.RunAsync();

            Console.Out.ShouldBeSameAs(originalConsoleOut);
            Console.Error.ShouldBeSameAs(originalConsoleError);

            var disconnect = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "disconnect",
                new { },
                3);
            disconnect.GetProperty("success").GetBoolean().ShouldBeTrue();
            disconnected = true;

            ReadAllDapMessages(outStream).Any(message =>
                message.TryGetProperty("event", out var eventName)
                && eventName.GetString() is "stopped" or "terminated" or "output").ShouldBeFalse();
            Console.Out.ShouldBeSameAs(originalConsoleOut);
            Console.Error.ShouldBeSameAs(originalConsoleError);
        }
        finally
        {
            if (!disconnected)
            {
                await SendDapRequestAsync(
                    server,
                    inStream,
                    outStream,
                    "disconnect",
                    new { },
                    4);
            }

            File.Delete(programPath);
        }
    }

    [Test]
    public async Task Launch_WithMissingProgram_DoesNotInitializeOrRedirectConsole()
    {
        var originalConsoleOut = Console.Out;
        var originalConsoleError = Console.Error;
        var missingProgramPath = Path.Combine(
            TestContext.CurrentContext.WorkDirectory,
            $"missing_dap_program_{Guid.NewGuid():N}.vil");
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        WriteDapRequest(inStream, "initialize", new { adapterID = "evil-debug" });
        WriteDapRequest(inStream, "launch", new { program = missingProgramPath }, seq: 2);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream);
        await server.RunAsync();

        var launchResponse = ReadAllDapMessages(outStream).Single(message =>
            message.TryGetProperty("request_seq", out var requestSeq)
            && requestSeq.GetInt32() == 2);
        launchResponse.GetProperty("success").GetBoolean().ShouldBeFalse();
        ReadAllDapMessages(outStream).Any(message =>
            message.TryGetProperty("event", out var eventName)
            && eventName.GetString() == "initialized").ShouldBeFalse();
        Console.Out.ShouldBeSameAs(originalConsoleOut);
        Console.Error.ShouldBeSameAs(originalConsoleError);
    }

    [Test]
    public async Task Pause_WhileProgramRuns_StopsAndContinuesToTermination()
    {
        var programPath = Path.Combine(
            TestContext.CurrentContext.WorkDirectory,
            $"dap_pause_while_running_{Guid.NewGuid():N}.vil");
        await File.WriteAllTextAsync(
            programPath,
            "io.println(\"dap_running_marker\"); rw val i = 0; while (i < 100000000) { i += 1; } io.println(\"dap_finished_marker\");");

        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();
        var server = new DapServer(inStream, outStream);
        var terminated = false;

        try
        {
            WriteDapRequest(inStream, "initialize", new { adapterID = "evil-debug" });
            WriteDapRequest(inStream, "launch", new { program = programPath }, seq: 2);
            WriteDapRequest(inStream, "configurationDone", new { }, seq: 3);
            inStream.Position = 0;
            await server.RunAsync();

            var runningOutput = await WaitForDapEventAsync(outStream, "output");
            (runningOutput.GetProperty("body").GetProperty("output").GetString() ?? string.Empty)
                .ShouldContain("dap_running_marker");

            var threads = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "threads",
                new { },
                4);
            var threadId = threads.GetProperty("body").GetProperty("threads")[0]
                .GetProperty("id")
                .GetInt32();

            var pauseResponse = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "pause",
                new { threadId },
                5);
            pauseResponse.GetProperty("success").GetBoolean().ShouldBeTrue();

            var stopped = await WaitForDapEventAsync(outStream, "stopped");
            stopped.GetProperty("body").GetProperty("reason").GetString().ShouldBe("pause");
            stopped.GetProperty("body").GetProperty("threadId").GetInt32().ShouldBe(threadId);

            var stackTrace = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "stackTrace",
                new { threadId },
                6);
            var topFrame = stackTrace.GetProperty("body").GetProperty("stackFrames")[0];
            topFrame.GetProperty("source").GetProperty("path").GetString().ShouldBe(programPath);
            topFrame.GetProperty("line").GetInt32().ShouldBe(1);
            var frameId = topFrame
                .GetProperty("id")
                .GetInt32();
            var scopes = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "scopes",
                new { frameId },
                7);
            var localsReference = scopes.GetProperty("body").GetProperty("scopes")
                .EnumerateArray()
                .Single(scope => scope.GetProperty("name").GetString() == "Locals")
                .GetProperty("variablesReference")
                .GetInt32();
            var setCounter = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "setVariable",
                new { variablesReference = localsReference, name = "i", value = "100000000" },
                8);
            setCounter.GetProperty("success").GetBoolean().ShouldBeTrue();

            var continueResponse = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "continue",
                new { threadId },
                9);
            continueResponse.GetProperty("success").GetBoolean().ShouldBeTrue();

            await WaitForDapEventAsync(outStream, "terminated");
            terminated = true;
            await WaitForDapEventAsync(outStream, "exited");

            var events = ReadAllDapMessages(outStream)
                .Where(message => message.TryGetProperty("event", out _))
                .ToArray();
            events.Count(message => message.GetProperty("event").GetString() == "stopped")
                .ShouldBe(1);
            events.Count(message => message.GetProperty("event").GetString() == "continued")
                .ShouldBe(1);
            events.Any(message => message.GetProperty("event").GetString() == "output"
                && message.GetProperty("body").GetProperty("output").GetString()!
                    .Contains("dap_finished_marker", StringComparison.Ordinal)).ShouldBeTrue();
        }
        finally
        {
            if (!terminated)
            {
                await SendDapRequestAsync(
                    server,
                    inStream,
                    outStream,
                    "disconnect",
                    new { },
                    10);
            }

            File.Delete(programPath);
        }
    }

    [Test]
    public async Task Launch_WithStandardOutputAndError_EmitsOutputEvents()
    {
        var originalConsoleOut = Console.Out;
        var originalConsoleError = Console.Error;
        var programPath = Path.Combine(
            TestContext.CurrentContext.WorkDirectory,
            $"dap_output_{Guid.NewGuid():N}.vil");
        await File.WriteAllTextAsync(programPath, "io.println(\"dap_stdout_marker\");");

        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        WriteDapRequest(inStream, "initialize", new { adapterID = "evil-debug" });
        WriteDapRequest(inStream, "launch", new { program = programPath, stopOnEntry = true }, seq: 2);
        WriteDapRequest(inStream, "configurationDone", new { }, seq: 3);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream);
        var threadId = 0;
        var resumed = false;
        var terminated = false;
        var exited = false;

        try
        {
            await server.RunAsync();

            var stopped = await WaitForDapEventAsync(outStream, "stopped");
            threadId = stopped.GetProperty("body").GetProperty("threadId").GetInt32();

            Console.Error.WriteLine("dap_stderr_marker");

            var requestStart = inStream.Length;
            inStream.Position = requestStart;
            WriteDapRequest(inStream, "continue", new { threadId }, seq: 4);
            inStream.Position = requestStart;
            await server.RunAsync();
            resumed = true;

            await WaitForDapEventAsync(outStream, "terminated");
            terminated = true;
            await WaitForDapEventAsync(outStream, "exited");
            exited = true;

            Console.Out.ShouldBeSameAs(originalConsoleOut);
            Console.Error.ShouldBeSameAs(originalConsoleError);

            var outputEvents = ReadAllDapMessages(outStream)
                .Where(message => message.TryGetProperty("event", out var eventValue)
                    && eventValue.GetString() == "output")
                .Select(message => message.GetProperty("body"))
                .ToArray();

            outputEvents.ShouldContain(body => body.GetProperty("category").GetString() == "stdout"
                && body.GetProperty("output").GetString()!.Contains("dap_stdout_marker", StringComparison.Ordinal));
            outputEvents.ShouldContain(body => body.GetProperty("category").GetString() == "stderr"
                && body.GetProperty("output").GetString()!.Contains("dap_stderr_marker", StringComparison.Ordinal));
        }
        finally
        {
            if (threadId != 0 && !resumed)
            {
                var requestStart = inStream.Length;
                inStream.Position = requestStart;
                WriteDapRequest(inStream, "continue", new { threadId }, seq: 5);
                inStream.Position = requestStart;
                await server.RunAsync();
                resumed = true;
            }

            if (resumed && !terminated)
            {
                await WaitForDapEventAsync(outStream, "terminated");
                terminated = true;
            }

            if (resumed && !exited)
            {
                await WaitForDapEventAsync(outStream, "exited");
            }

            File.Delete(programPath);
        }
    }

}

public partial class DapProtocolTests
{
    [Test]
    public async Task Initialize_HidesNativeDisassemblyButAdvertisesInstructionBreakpointSupport()
    {
        var (vm, session, rootChunk) = CreateTestContext("val a = 1;");
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        WriteDapRequest(inStream, "initialize", new { adapterID = "evil-debug" });
        WriteDapRequest(inStream, "disconnect", seq: 2);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream, vm, session, rootChunk);
        await server.RunAsync();

        var messages = ReadAllDapMessages(outStream);
        var initResp = messages.Find(m => m.TryGetProperty("command", out var cmd) && cmd.GetString() == "initialize");
        initResp.ValueKind.ShouldNotBe(JsonValueKind.Undefined);
        initResp.GetProperty("success").GetBoolean().ShouldBeTrue();

        var body = initResp.GetProperty("body");
        body.GetProperty("supportsDisassembleRequest").GetBoolean().ShouldBeFalse();
        body.GetProperty("supportsInstructionBreakpoints").GetBoolean().ShouldBeTrue();
        body.GetProperty("supportsSteppingGranularity").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Initialize_WithExceptionInfoRequest_AdvertisesSupport()
    {
        var (vm, session, rootChunk) = CreateTestContext("val a = 1;");
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        WriteDapRequest(inStream, "initialize", new { adapterID = "evil-debug" });
        WriteDapRequest(inStream, "disconnect", seq: 2);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream, vm, session, rootChunk);
        await server.RunAsync();

        var response = ReadAllDapMessages(outStream)
            .Single(message => message.TryGetProperty("command", out var command)
                && command.GetString() == "initialize");
        response.GetProperty("body")
            .GetProperty("supportsExceptionInfoRequest")
            .GetBoolean()
            .ShouldBeTrue();
    }

}

[TestFixture]
public class DapExceptionTests : DapServerTestBase
{
    [Test]
    public async Task ExceptionInfo_WithNestedCausesAndScriptStack_ReportsCauseChainAndFrames()
    {
        const string source = """
            fn fail() {
                val marker = 42;
                throw error("outer failure") {
                    cause: error("inner failure") {
                        cause: "deepest failure"
                    }
                };
            }

            fn main() {
                fail();
            }

            main();
            """;
        var programPath = Path.Combine(
            TestContext.CurrentContext.WorkDirectory,
            $"dap_nested_exception_{Guid.NewGuid():N}.vil");
        await File.WriteAllTextAsync(programPath, source);

        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();
        
        WriteDapRequest(
            inStream,
            "initialize",
            new { adapterID = "evil-debug" }, 
            seq: 1
        );
        
        WriteDapRequest(
            inStream,
            "launch",
            new { program = programPath },
            seq: 2
        );

        WriteDapRequest(
            inStream,
            "configurationDone",
            new { },
            seq: 3
        );
        
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream);
        await server.RunAsync();

        try
        {
            var stopped = await WaitForDapEventAsync(outStream, "stopped");
            stopped.GetProperty("body").GetProperty("reason").GetString().ShouldBe("exception");
            var threadId = stopped.GetProperty("body").GetProperty("threadId").GetInt32();

            var response = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "exceptionInfo",
                new { threadId },
                4);

            response.GetProperty("success").GetBoolean().ShouldBeTrue();
            var details = response.GetProperty("body").GetProperty("details");
            (details.GetProperty("message").GetString() ?? string.Empty).ShouldContain("outer failure");
            var innerException = details.GetProperty("innerException")[0];
            (innerException.GetProperty("message").GetString() ?? string.Empty).ShouldContain("inner failure");
            (innerException.GetProperty("innerException")[0]
                .GetProperty("message")
                .GetString()
                ?? string.Empty).ShouldContain("deepest failure");

            var stackTrace = details.GetProperty("stackTrace").GetString() ?? string.Empty;
            stackTrace.ShouldContain(programPath);
            stackTrace.ShouldContain("fail");
            stackTrace.ShouldContain("main");

            var stackTraceResponse = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "stackTrace",
                new { threadId },
                5);
            var stackFrames = stackTraceResponse.GetProperty("body").GetProperty("stackFrames");
            var frameNames = stackFrames.EnumerateArray()
                .Select(frame => frame.GetProperty("name").GetString() ?? string.Empty)
                .ToArray();
            frameNames.Any(name => name == "fail").ShouldBeTrue();
            frameNames.Any(name => name == "main").ShouldBeTrue();
            stackFrames[0].GetProperty("source").GetProperty("path").GetString()
                .ShouldBe(programPath);
            stackFrames[0].GetProperty("line").GetInt32().ShouldBe(3);

            var scopesResponse = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "scopes",
                new { frameId = stackFrames[0].GetProperty("id").GetInt32() },
                6
            );
            
            var localsReference = scopesResponse.GetProperty("body").GetProperty("scopes")
                .EnumerateArray()
                .Single(scope => scope.GetProperty("name").GetString() == "Locals")
                .GetProperty("variablesReference")
                .GetInt32();
            
            var localsResponse = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "variables",
                new { variablesReference = localsReference },
                7
            );
            
            (FindVariable(localsResponse.GetProperty("body").GetProperty("variables"), "marker")
                .GetProperty("value")
                .GetString() ?? string.Empty).ShouldContain("42");

            var evaluateResponse = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "evaluate",
                new { expression = "fail()", frameId = stackFrames[0].GetProperty("id").GetInt32(), context = "hover" },
                9
            );
            
            var evaluateBody = evaluateResponse.GetProperty("body");
            evaluateBody.GetProperty("type").GetString().ShouldBe("Error");
            (evaluateBody.GetProperty("result").GetString() ?? string.Empty).ShouldContain("outer failure");
            var exceptionReference = evaluateBody.GetProperty("variablesReference").GetInt32();
            exceptionReference.ShouldBeGreaterThan(0);

            var exceptionVariablesResponse = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "variables",
                new { variablesReference = exceptionReference },
                9);
            var exceptionVariables = exceptionVariablesResponse.GetProperty("body").GetProperty("variables");
            (FindVariable(exceptionVariables, "message")
                .GetProperty("value")
                .GetString() ?? string.Empty).ShouldContain("outer failure");
            
            var innerExceptionReference = FindVariable(exceptionVariables, "innerException[0]")
                .GetProperty("variablesReference")
                .GetInt32();
            
            innerExceptionReference.ShouldBeGreaterThan(0);

            var innerExceptionVariablesResponse = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "variables",
                new { variablesReference = innerExceptionReference },
                10
            );
            
            var innerExceptionVariables = innerExceptionVariablesResponse
                .GetProperty("body")
                .GetProperty("variables");
            
            (FindVariable(innerExceptionVariables, "message")
                .GetProperty("value")
                .GetString() ?? string.Empty).ShouldContain("inner failure");
            
            FindVariable(innerExceptionVariables, "innerException[0]")
                .GetProperty("variablesReference")
                .GetInt32()
                .ShouldBeGreaterThan(0);
        }
        finally
        {
            await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "disconnect",
                null,
                7
            );
            
            File.Delete(programPath);
        }
    }

}

[TestFixture]
public class DapDisassemblyTests : DapServerTestBase
{
    [Test]
    public async Task Disassemble_WithSourceMappedChunk_ReturnsDecodedBytecode()
    {
        var source = @"
val x = 10;
val y = 20;
val z = x + y;
";
        var (vm, session, rootChunk) = CreateTestContext(source, "math_test.vil");
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        WriteDapRequest(inStream, "disassemble", new
        {
            memoryReference = "0x0000",
            instructionCount = 10,
            resolveSymbols = true
        }, seq: 1);
        WriteDapRequest(inStream, "disconnect", seq: 2);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream, vm, session, rootChunk);
        await server.RunAsync();

        var messages = ReadAllDapMessages(outStream);
        var disResp = messages.Find(m => m.TryGetProperty("command", out var cmd) && cmd.GetString() == "disassemble");
        disResp.ValueKind.ShouldNotBe(JsonValueKind.Undefined);
        disResp.GetProperty("success").GetBoolean().ShouldBeTrue();

        var instructions = disResp.GetProperty("body").GetProperty("instructions");
        instructions.GetArrayLength().ShouldBeGreaterThan(0);

        var first = instructions[0];
        first.GetProperty("address").GetString().ShouldBe("0x0000");
        first.GetProperty("instructionBytes").GetString().ShouldNotBeNullOrEmpty();
        first.GetProperty("instruction").GetString().ShouldNotBeNullOrEmpty();

        // Source mapping verification
        first.TryGetProperty("location", out var loc).ShouldBeTrue();
        loc.GetProperty("name").GetString().ShouldBe("math_test.vil");
        loc.GetProperty("path").GetString().ShouldBe("math_test.vil");
        first.GetProperty("line").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task Disassemble_WithOffsetAndCount_ReturnsRequestedInstructionWindow()
    {
        var source = @"
val a = 1;
val b = 2;
val c = 3;
val d = 4;
val e = 5;
";
        var (vm, session, rootChunk) = CreateTestContext(source, "window_test.vil");
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        WriteDapRequest(inStream, "disassemble", new
        {
            memoryReference = "0x0000",
            instructionOffset = 2,
            instructionCount = 2,
            resolveSymbols = true
        }, seq: 1);
        WriteDapRequest(inStream, "disconnect", seq: 2);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream, vm, session, rootChunk);
        await server.RunAsync();

        var messages = ReadAllDapMessages(outStream);
        var disResp = messages.Find(m => m.TryGetProperty("command", out var cmd) && cmd.GetString() == "disassemble");
        disResp.GetProperty("success").GetBoolean().ShouldBeTrue();

        var instructions = disResp.GetProperty("body").GetProperty("instructions");
        instructions.GetArrayLength().ShouldBe(2);
    }

    [Test]
    public async Task Disassemble_WithSubchunkFunction_ReturnsFunctionInstructions()
    {
        var source = @"
fn add(x, y) {
    ret x + y;
}

val res = add(10, 20);
";
        var (vm, session, rootChunk) = CreateTestContext(source, "subchunk_test.vil");
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        WriteDapRequest(inStream, "disassemble", new
        {
            memoryReference = "add",
            instructionCount = 10,
            resolveSymbols = true
        }, seq: 1);
        WriteDapRequest(inStream, "disconnect", seq: 2);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream, vm, session, rootChunk);
        await server.RunAsync();

        var messages = ReadAllDapMessages(outStream);
        var disResp = messages.Find(m => m.TryGetProperty("command", out var cmd) && cmd.GetString() == "disassemble");
        disResp.GetProperty("success").GetBoolean().ShouldBeTrue();

        var instructions = disResp.GetProperty("body").GetProperty("instructions");
        instructions.GetArrayLength().ShouldBeGreaterThan(0);

        // First instruction should have symbol "add"
        var first = instructions[0];
        first.GetProperty("symbol").GetString().ShouldBe("add");
    }

}

public partial class DapBreakpointTests
{
    [Test]
    public async Task SetInstructionBreakpoints_WithAddressReference_BindsBreakpoint()
    {
        var source = @"
val a = 100;
val b = 200;
val c = a + b;
";
        var (vm, session, rootChunk) = CreateTestContext(source, "inst_bp_test.vil");
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        WriteDapRequest(inStream, "setInstructionBreakpoints", new
        {
            breakpoints = new[]
            {
                new
                {
                    instructionReference = "0x0000",
                    offset = 0,
                    condition = "a == 100"
                }
            }
        }, seq: 1);
        WriteDapRequest(inStream, "disconnect", seq: 2);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream, vm, session, rootChunk);
        await server.RunAsync();

        var messages = ReadAllDapMessages(outStream);
        var bpResp = messages.Find(m => m.TryGetProperty("command", out var cmd) && cmd.GetString() == "setInstructionBreakpoints");
        bpResp.GetProperty("success").GetBoolean().ShouldBeTrue();

        var breakpoints = bpResp.GetProperty("body").GetProperty("breakpoints");
        breakpoints.GetArrayLength().ShouldBe(1);
        breakpoints[0].GetProperty("verified").GetBoolean().ShouldBeTrue();
        breakpoints[0].GetProperty("instructionReference").GetString().ShouldBe("0x0000");
        breakpoints[0].GetProperty("id").GetInt32().ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task SetBreakpoints_WithSourceLine_BindsEvilSourceLine()
    {
        const string fileName = "source_breakpoint.vil";
        var source = "val first = 100;\nval second = 200;";
        var (vm, session, rootChunk) = CreateTestContext(source, fileName);
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        WriteDapRequest(inStream, "setBreakpoints", new
        {
            source = new { name = fileName, path = fileName },
            breakpoints = new[] { new { line = 2 } }
        }, seq: 1);
        WriteDapRequest(inStream, "disconnect", seq: 2);
        inStream.Position = 0;

        var server = new DapServer(inStream, outStream, vm, session, rootChunk);
        await server.RunAsync();

        var messages = ReadAllDapMessages(outStream);
        var breakpointResponse = messages.Find(message =>
            message.TryGetProperty("command", out var command) && command.GetString() == "setBreakpoints");
        breakpointResponse.GetProperty("success").GetBoolean().ShouldBeTrue();

        var breakpoints = breakpointResponse.GetProperty("body").GetProperty("breakpoints");
        breakpoints.GetArrayLength().ShouldBe(1);
        breakpoints[0].GetProperty("verified").GetBoolean().ShouldBeTrue();
        breakpoints[0].GetProperty("line").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task StackTrace_AtSourceBreakpoint_ReportsCurrentLine()
    {
        const string fileName = "stack_trace_breakpoint.vil";
        const string source = "val first = 100;\nval second = 200;\nval third = 300;";
        var (vm, session, rootChunk) = CreateTestContext(source, fileName);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();
        var server = new DapServer(inStream, outStream, vm, session, rootChunk);

        var breakpointResponse = await SendDapRequestAsync(
            server,
            inStream,
            outStream,
            "setBreakpoints",
            new
            {
                source = new { name = fileName, path = fileName },
                breakpoints = new[] { new { line = 2 } }
            },
            1);
        var breakpoint = breakpointResponse.GetProperty("body").GetProperty("breakpoints")[0];
        breakpoint.GetProperty("verified").GetBoolean().ShouldBeTrue();
        breakpoint.GetProperty("line").GetInt32().ShouldBe(2);

        session.OnStopped += (_, _, _) => stopped.TrySetResult();

        var executionTask = Task.Run(async () =>
        {
            vm.Run();
            vm.MainFiber.Schedule(rootChunk);
            await vm.MainFiber.BlockUntilFinishedAsync();
            vm.Stop();
        });
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(10));

        try
        {
            var response = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "stackTrace",
                new { threadId = vm.MainFiber.GetHashCode() },
                2);

            response.GetProperty("body")
                .GetProperty("stackFrames")[0]
                .GetProperty("line")
                .GetInt32()
                .ShouldBe(2);
        }
        finally
        {
            session.Continue();
            await executionTask.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

}

public partial class DapServerInspectionTests
{
    [Test]
    public async Task Variables_WithNestedCollectionsAndResume_ExposesValuesAndInvalidatesReferences()
    {
        const string fileName = "dap_values.vil";
        var source = """
            fn inspect(argArray, argTable) {
                val localArray = [1, [2, { leaf: 3 }]];
                val ready = true;
                val availableGlobal = 99;
                val localTable = { label: "text", nested: [4, { child: 5 }] };
                val emptyArray = [];
                val emptyTable = {};
                val cyclicTable = {};
                localTable[1] = "one";
                cyclicTable["self"] = cyclicTable;
                val breakpointAnchor = "${localArray[0] + 1}";
            }

            inspect([6, [7]], { outer: 8 });
            """;
        
        var (vm, session, rootChunk) = CreateTestContext(
            source,
            fileName
        );
        
        var globalTable = new Table
        {
            [new DynamicValue("child")] = new DynamicValue("global child")
        };
        var getterEvaluations = 0;
        var setterEvaluations = 0;
        var accessorTable = new PropertyTable();
        accessorTable.AddGetter("readOnly", _ =>
        {
            getterEvaluations++;
            return new DynamicValue(42d);
        });
        accessorTable[new DynamicValue("writeOnly")] = new DynamicValue("stored value");
        accessorTable.AddSetter("writeOnly", (key, value) =>
        {
            setterEvaluations++;
            return (key, value);
        });
        vm.Global[new DynamicValue("availableGlobal")] = new DynamicValue(17d);
        vm.Global[new DynamicValue("hoverGlobalValue")] = new DynamicValue(23d);
        vm.Global[new DynamicValue("availableGlobalTable")] = new DynamicValue(globalTable);
        vm.Global[new DynamicValue("accessorTable")] = new DynamicValue(accessorTable);
        vm.Global[new DynamicValue("availableFunction")] = new DynamicValue(rootChunk["inspect"]!);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.AddBreakpoint(new SourceLocation(fileName, 11, 0));
        session.OnStopped += (_, _, _) => stopped.TrySetResult();

        var executionTask = Task.Run(async () =>
        {
            vm.Run();
            vm.MainFiber.Schedule(rootChunk);
            await vm.MainFiber.BlockUntilFinishedAsync();
            vm.Stop();
        });
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(10));

        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();
        var server = new DapServer(inStream, outStream, vm, session, rootChunk);

        var stackTraceResponse = await SendDapRequestAsync(server, inStream, outStream, "stackTrace", new { threadId = vm.MainFiber.GetHashCode() }, 1);
        var topFrame = stackTraceResponse.GetProperty("body").GetProperty("stackFrames")[0];
        var debugMapping = $"root={rootChunk.DebugDatabase.GetFirstIPForLine(11)}, function={rootChunk["inspect"]?.DebugDatabase.GetFirstIPForLine(11)}";
        topFrame.GetProperty("name").GetString().ShouldBe("inspect", debugMapping);
        var frameId = topFrame.GetProperty("id").GetInt32();
        await SendDapRequestAsync(server, inStream, outStream, "stackTrace", new { threadId = vm.MainFiber.GetHashCode() }, 20);
        var scopesResponse = await SendDapRequestAsync(server, inStream, outStream, "scopes", new { frameId }, 2);
        var scopes = scopesResponse.GetProperty("body").GetProperty("scopes");
        var globalsScope = FindVariable(scopes, "Globals");
        globalsScope.GetProperty("presentationHint").GetString().ShouldBe("globals");
        var globalsRef = globalsScope.GetProperty("variablesReference").GetInt32();
        globalsRef.ShouldBeGreaterThan(0);
        var localsRef = FindVariable(scopes, "Locals").GetProperty("variablesReference").GetInt32();
        var argumentsRef = FindVariable(scopes, "Arguments").GetProperty("variablesReference").GetInt32();
        var repeatedScopes = (await SendDapRequestAsync(
            server,
            inStream,
            outStream,
            "scopes",
            new { frameId },
            46)).GetProperty("body").GetProperty("scopes");
        FindVariable(repeatedScopes, "Globals").GetProperty("variablesReference").GetInt32().ShouldBe(globalsRef);
        FindVariable(repeatedScopes, "Locals").GetProperty("variablesReference").GetInt32().ShouldBe(localsRef);
        FindVariable(repeatedScopes, "Arguments").GetProperty("variablesReference").GetInt32().ShouldBe(argumentsRef);
        var initialGlobalsResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = globalsRef }, 32);
        var initialGlobals = initialGlobalsResponse.GetProperty("body").GetProperty("variables");
        var accessorTableRef = FindVariable(initialGlobals, "accessorTable").GetProperty("variablesReference").GetInt32();

        var setLocalResponse = await SendDapRequestAsync(server, inStream, outStream, "setVariable", new
        {
            variablesReference = localsRef,
            name = "ready",
            value = "false"
        }, 33);
        var setLocalBody = setLocalResponse.GetProperty("body");
        setLocalBody.GetProperty("type").GetString().ShouldBe("Boolean");
        (setLocalBody.GetProperty("value").GetString() ?? string.Empty).ShouldContain("False");

        var updatedLocalsResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = localsRef }, 34);
        (FindVariable(updatedLocalsResponse.GetProperty("body").GetProperty("variables"), "ready").GetProperty("value").GetString() ?? string.Empty).ShouldContain("False");

        var setGlobalResponse = await SendDapRequestAsync(server, inStream, outStream, "setVariable", new
        {
            variablesReference = globalsRef,
            name = "availableGlobal",
            value = "18"
        }, 35);
        setGlobalResponse.GetProperty("body").GetProperty("type").GetString().ShouldBe("Number");
        vm.Global[new DynamicValue("availableGlobal")].Type.ShouldBe(DynamicValueType.Number);
        vm.Global[new DynamicValue("availableGlobal")].Number.ShouldBe(18d);

        var currentLocals = (await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = localsRef }, 36))
            .GetProperty("body").GetProperty("variables");
        var localArrayReference = FindVariable(currentLocals, "localArray").GetProperty("variablesReference").GetInt32();
        var setArrayResponse = await SendDapRequestAsync(server, inStream, outStream, "setVariable", new
        {
            variablesReference = localArrayReference,
            name = "0",
            value = "12"
        }, 37);
        setArrayResponse.GetProperty("body").GetProperty("type").GetString().ShouldBe("Number");
        var updatedArrayVariables = (await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = localArrayReference }, 38))
            .GetProperty("body").GetProperty("variables");
        (FindVariable(updatedArrayVariables, "0").GetProperty("value").GetString() ?? string.Empty).ShouldContain("12");

        var localTableReference = FindVariable(
            (await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = localsRef }, 41))
                .GetProperty("body").GetProperty("variables"),
            "localTable").GetProperty("variablesReference").GetInt32();
        var setTableResponse = await SendDapRequestAsync(server, inStream, outStream, "setVariable", new
        {
            variablesReference = localTableReference,
            name = "[\"label\"]",
            value = "\"updated\""
        }, 39);
        setTableResponse.GetProperty("body").GetProperty("type").GetString().ShouldBe("String");

        getterEvaluations.ShouldBe(0);
        setterEvaluations.ShouldBe(0);
        var setSetterResponse = await SendDapRequestAsync(server, inStream, outStream, "setVariable", new
        {
            variablesReference = accessorTableRef,
            name = "set :: [\"writeOnly\"]",
            value = "44"
        }, 40);
        setSetterResponse.GetProperty("body").GetProperty("type").GetString().ShouldBe("Number");
        setterEvaluations.ShouldBe(1);
        accessorTable[new DynamicValue("writeOnly")].Number.ShouldBe(44d);

        var globalsResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = globalsRef }, 21);
        var globals = globalsResponse.GetProperty("body").GetProperty("variables");
        (FindVariable(globals, "availableGlobal").GetProperty("value").GetString() ?? string.Empty).ShouldContain("18");
        var availableFunction = FindVariable(globals, "availableFunction");
        availableFunction.GetProperty("type").GetString().ShouldBe("Chunk");
        availableFunction.GetProperty("value").GetString().ShouldBe("Function inspect(2)");
        var globalTableRef = FindVariable(globals, "availableGlobalTable").GetProperty("variablesReference").GetInt32();
        globalTableRef.ShouldBeGreaterThan(0);
        var globalTableResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = globalTableRef }, 22);
        (FindVariable(globalTableResponse.GetProperty("body").GetProperty("variables"), "[\"child\"]").GetProperty("value").GetString() ?? string.Empty).ShouldContain("global child");
        var accessorTableVariable = FindVariable(globals, "accessorTable");
        accessorTableVariable.GetProperty("value").GetString().ShouldBe("Table (3)");
        accessorTableVariable.GetProperty("variablesReference").GetInt32().ShouldBe(accessorTableRef);
        accessorTableRef = accessorTableVariable.GetProperty("variablesReference").GetInt32();
        var accessorTableResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = accessorTableRef }, 32);
        var accessorVariables = accessorTableResponse.GetProperty("body").GetProperty("variables");
        var getterVariable = FindVariable(accessorVariables, "get :: [\"readOnly\"]");
        (getterVariable.GetProperty("value").GetString() ?? string.Empty).ShouldContain("42");
        (FindVariable(accessorVariables, "[\"writeOnly\"]").GetProperty("value").GetString() ?? string.Empty).ShouldContain("44");
        var setterVariable = FindVariable(accessorVariables, "set :: [\"writeOnly\"]");
        var setterDescription = setterVariable.GetProperty("value").GetString() ?? string.Empty;
        setterDescription.ShouldContain("<unreadable>");
        setterDescription.ShouldContain(nameof(DapServerInspectionTests));
        setterVariable.GetProperty("type").GetString().ShouldBe("Setter");
        getterEvaluations.ShouldBe(1);
        setterEvaluations.ShouldBe(1);

        var localsResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = localsRef }, 3);
        var locals = localsResponse.GetProperty("body").GetProperty("variables");
        var localArray = FindVariable(locals, "localArray");
        var localTable = FindVariable(locals, "localTable");
        var emptyArray = FindVariable(locals, "emptyArray");
        var emptyTable = FindVariable(locals, "emptyTable");
        var cyclicTable = FindVariable(locals, "cyclicTable");
        var localArrayRef = localArray.GetProperty("variablesReference").GetInt32();
        var localTableRef = localTable.GetProperty("variablesReference").GetInt32();
        localArrayRef.ShouldBe(localArrayReference);
        localTableRef.ShouldBe(localTableReference);
        localArrayRef.ShouldBeGreaterThan(0);
        localTableRef.ShouldBeGreaterThan(0);
        emptyArray.GetProperty("variablesReference").GetInt32().ShouldBeGreaterThan(0);
        emptyTable.GetProperty("variablesReference").GetInt32().ShouldBeGreaterThan(0);
        FindVariable(locals, "ready").GetProperty("variablesReference").GetInt32().ShouldBe(0);

        var argumentsResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = argumentsRef }, 4);
        var arguments = argumentsResponse.GetProperty("body").GetProperty("variables");
        FindVariable(arguments, "argArray").GetProperty("variablesReference").GetInt32().ShouldBeGreaterThan(0);
        FindVariable(arguments, "argTable").GetProperty("variablesReference").GetInt32().ShouldBeGreaterThan(0);

        var setArgumentResponse = await SendDapRequestAsync(server, inStream, outStream, "setVariable", new
        {
            variablesReference = argumentsRef,
            name = "argArray",
            value = "51"
        }, 42);
        setArgumentResponse.GetProperty("body").GetProperty("type").GetString().ShouldBe("Number");
        var updatedArguments = (await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = argumentsRef }, 43))
            .GetProperty("body").GetProperty("variables");
        (FindVariable(updatedArguments, "argArray").GetProperty("value").GetString() ?? string.Empty).ShouldContain("51");

        var invalidSetResponse = await SendDapRequestAsync(server, inStream, outStream, "setVariable", new
        {
            variablesReference = localsRef,
            name = "notVisibleInThisScope",
            value = "99"
        }, 44);
        invalidSetResponse.GetProperty("success").GetBoolean().ShouldBeFalse();
        vm.Global[new DynamicValue("notVisibleInThisScope")].Type.ShouldBe(DynamicValueType.Nil);

        var arrayResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = localArrayRef }, 5);
        var arrayVariables = arrayResponse.GetProperty("body").GetProperty("variables");
        arrayVariables.GetArrayLength().ShouldBe(2);
        (FindVariable(arrayVariables, "0").GetProperty("value").GetString() ?? string.Empty).ShouldContain("12");
        var nestedArrayRef = FindVariable(arrayVariables, "1").GetProperty("variablesReference").GetInt32();
        nestedArrayRef.ShouldBeGreaterThan(0);
        var repeatedArrayVariables = (await SendDapRequestAsync(
            server,
            inStream,
            outStream,
            "variables",
            new { variablesReference = localArrayRef },
            47)).GetProperty("body").GetProperty("variables");
        FindVariable(repeatedArrayVariables, "1").GetProperty("variablesReference").GetInt32().ShouldBe(nestedArrayRef);

        var nestedArrayResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = nestedArrayRef, start = 1, count = 1 }, 6);
        var nestedArrayVariables = nestedArrayResponse.GetProperty("body").GetProperty("variables");
        nestedArrayVariables.GetArrayLength().ShouldBe(1);
        nestedArrayVariables[0].GetProperty("name").GetString().ShouldBe("1");
        var nestedTableRef = nestedArrayVariables[0].GetProperty("variablesReference").GetInt32();
        nestedTableRef.ShouldBeGreaterThan(0);

        var tableResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = localTableRef }, 7);
        var tableVariables = tableResponse.GetProperty("body").GetProperty("variables");
        var labelVariable = FindVariable(tableVariables, "[\"label\"]");
        labelVariable.GetProperty("variablesReference").GetInt32().ShouldBe(0);
        (labelVariable.GetProperty("value").GetString() ?? string.Empty).ShouldContain("updated");
        (FindVariable(tableVariables, "[1]").GetProperty("value").GetString() ?? string.Empty).ShouldContain("one");
        var nestedTableArrayRef = FindVariable(tableVariables, "[\"nested\"]").GetProperty("variablesReference").GetInt32();
        nestedTableArrayRef.ShouldBeGreaterThan(0);

        var nestedTableResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = nestedTableRef }, 8);
        var nestedTableVariables = nestedTableResponse.GetProperty("body").GetProperty("variables");
        (FindVariable(nestedTableVariables, "[\"leaf\"]").GetProperty("value").GetString() ?? string.Empty).ShouldContain("3");
        var nestedTableArrayResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = nestedTableArrayRef }, 9);
        var nestedTableArrayVariables = nestedTableArrayResponse.GetProperty("body").GetProperty("variables");
        FindVariable(nestedTableArrayVariables, "1").GetProperty("variablesReference").GetInt32().ShouldBeGreaterThan(0);

        var cyclicTableResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = cyclicTable.GetProperty("variablesReference").GetInt32() }, 10);
        var cyclicChild = FindVariable(cyclicTableResponse.GetProperty("body").GetProperty("variables"), "[\"self\"]");
        cyclicChild.GetProperty("variablesReference").GetInt32().ShouldBe(0);
        (cyclicChild.GetProperty("value").GetString() ?? string.Empty).ShouldContain("cycle");

        var evaluateArrayResponse = await SendDapRequestAsync(server, inStream, outStream, "evaluate", new { expression = "localArray", frameId, context = "hover" }, 11);
        var evaluatedArray = evaluateArrayResponse.GetProperty("body");
        evaluatedArray.GetProperty("result").GetString().ShouldBe("Array (2)");
        evaluatedArray.GetProperty("type").GetString().ShouldBe("Array");
        var evaluatedArrayRef = evaluatedArray.GetProperty("variablesReference").GetInt32();
        evaluatedArrayRef.ShouldBeGreaterThan(0);
        var evaluatedArrayChildren = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = evaluatedArrayRef }, 12);
        evaluatedArrayChildren.GetProperty("body").GetProperty("variables").GetArrayLength().ShouldBe(2);

        var evaluateTableResponse = await SendDapRequestAsync(server, inStream, outStream, "evaluate", new { expression = "localTable", frameId, context = "hover" }, 13);
        var evaluatedTable = evaluateTableResponse.GetProperty("body");
        evaluatedTable.GetProperty("result").GetString().ShouldBe("Table (3)");
        evaluatedTable.GetProperty("type").GetString().ShouldBe("Table");
        var evaluatedTableRef = evaluatedTable.GetProperty("variablesReference").GetInt32();
        evaluatedTableRef.ShouldBeGreaterThan(0);
        var evaluatedTableChildren = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = evaluatedTableRef }, 14);
        var evaluatedTableLabel = FindVariable(evaluatedTableChildren.GetProperty("body").GetProperty("variables"), "[\"label\"]");
        (evaluatedTableLabel.GetProperty("value").GetString() ?? string.Empty).ShouldContain("updated");

        var evaluatePrimitiveResponse = await SendDapRequestAsync(server, inStream, outStream, "evaluate", new { expression = "ready", frameId, context = "hover" }, 15);
        var evaluatedPrimitive = evaluatePrimitiveResponse.GetProperty("body");
        (evaluatedPrimitive.GetProperty("result").GetString() ?? string.Empty).ShouldContain("False");
        evaluatedPrimitive.GetProperty("variablesReference").GetInt32().ShouldBe(0);

        var evaluateInterpolatedExpressionResponse = await SendDapRequestAsync(server, inStream, outStream, "evaluate", new { expression = "localArray[0] + 1", frameId, context = "hover" }, 28);
        (evaluateInterpolatedExpressionResponse.GetProperty("body").GetProperty("result").GetString() ?? string.Empty).ShouldContain("13");

        var evaluateGlobalPrimitiveResponse = await SendDapRequestAsync(server, inStream, outStream, "evaluate", new { expression = "hoverGlobalValue", frameId, context = "hover" }, 24);
        (evaluateGlobalPrimitiveResponse.GetProperty("body").GetProperty("result").GetString() ?? string.Empty).ShouldContain("23");
        evaluateGlobalPrimitiveResponse.GetProperty("body").GetProperty("variablesReference").GetInt32().ShouldBe(0);

        var evaluateGlobalTableResponse = await SendDapRequestAsync(server, inStream, outStream, "evaluate", new { expression = "availableGlobalTable", frameId, context = "hover" }, 25);
        var evaluatedGlobalTable = evaluateGlobalTableResponse.GetProperty("body");
        evaluatedGlobalTable.GetProperty("result").GetString().ShouldBe("Table (1)");
        var evaluatedGlobalTableRef = evaluatedGlobalTable.GetProperty("variablesReference").GetInt32();
        evaluatedGlobalTableRef.ShouldBeGreaterThan(0);
        var evaluatedGlobalTableChildren = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = evaluatedGlobalTableRef }, 26);
        (FindVariable(evaluatedGlobalTableChildren.GetProperty("body").GetProperty("variables"), "[\"child\"]").GetProperty("value").GetString() ?? string.Empty).ShouldContain("global child");

        var evaluateRuntimePropertyTableResponse = await SendDapRequestAsync(server, inStream, outStream, "evaluate", new { expression = "time.stamp", frameId, context = "hover" }, 29);
        var evaluatedRuntimePropertyTable = evaluateRuntimePropertyTableResponse.GetProperty("body");
        evaluatedRuntimePropertyTable.GetProperty("result").GetString().ShouldBe("Table (2)");
        evaluatedRuntimePropertyTable.GetProperty("type").GetString().ShouldBe("Table");
        var runtimePropertyTableRef = evaluatedRuntimePropertyTable.GetProperty("variablesReference").GetInt32();
        runtimePropertyTableRef.ShouldBeGreaterThan(0);
        var runtimePropertyTableChildren = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = runtimePropertyTableRef }, 30);
        var runtimeProperties = runtimePropertyTableChildren.GetProperty("body").GetProperty("variables");
        runtimeProperties.GetArrayLength().ShouldBe(2);
        var millisecondsProperty = FindVariable(runtimeProperties, "get :: [\"ms\"]");
        millisecondsProperty.GetProperty("type").GetString().ShouldBe("Getter");
        millisecondsProperty.GetProperty("variablesReference").GetInt32().ShouldBe(0);
        var secondsProperty = FindVariable(runtimeProperties, "get :: [\"secs\"]");
        secondsProperty.GetProperty("type").GetString().ShouldBe("Getter");
        secondsProperty.GetProperty("variablesReference").GetInt32().ShouldBe(0);

        var evaluateRuntimePropertyValueResponse = await SendDapRequestAsync(server, inStream, outStream, "evaluate", new { expression = "time.stamp.ms", frameId, context = "hover" }, 31);
        var evaluatedRuntimePropertyValue = evaluateRuntimePropertyValueResponse.GetProperty("body");
        evaluatedRuntimePropertyValue.GetProperty("type").GetString().ShouldBe("Number");
        evaluatedRuntimePropertyValue.GetProperty("variablesReference").GetInt32().ShouldBe(0);

        var evaluateShadowedGlobalResponse = await SendDapRequestAsync(server, inStream, outStream, "evaluate", new { expression = "availableGlobal", frameId, context = "hover" }, 27);
        (evaluateShadowedGlobalResponse.GetProperty("body").GetProperty("result").GetString() ?? string.Empty).ShouldContain("99");

        var emptyArrayResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = emptyArray.GetProperty("variablesReference").GetInt32() }, 16);
        emptyArrayResponse.GetProperty("body").GetProperty("variables").GetArrayLength().ShouldBe(0);
        var emptyTableResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = emptyTable.GetProperty("variablesReference").GetInt32() }, 17);
        emptyTableResponse.GetProperty("body").GetProperty("variables").GetArrayLength().ShouldBe(0);

        await SendDapRequestAsync(server, inStream, outStream, "continue", new { threadId = vm.MainFiber.GetHashCode() }, 18);
        await executionTask.WaitAsync(TimeSpan.FromSeconds(10));
        var staleResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = localArrayRef }, 19);
        staleResponse.GetProperty("body").GetProperty("variables").GetArrayLength().ShouldBe(0);
        var staleGlobalsResponse = await SendDapRequestAsync(server, inStream, outStream, "variables", new { variablesReference = globalsRef }, 23);
        staleGlobalsResponse.GetProperty("body").GetProperty("variables").GetArrayLength().ShouldBe(0);
        await SendDapRequestAsync(server, inStream, outStream, "disconnect", new { }, 20);
    }

    [Test]
    public async Task Evaluate_WithTimeExpressionInInterpolation_DoesNotCrashFiber()
    {
        const string fileName = "dap_interpolated_time.vil";
        const string expression = "time.stamp.ms-start";
        
        const string source = """
            fn main(a, b, c = 4) {
                val x = {
                    y: {
                        a: "hello"
                    },
                    z: 123,
                    w: [1, 2, 3, 4, 21, 37]
                };
                rw val i = 0;
                val start = time.stamp.ms;
                while (i < 2) {
                    i++;
                }
                val elapsed = "${time.stamp.ms-start}ms";
            }
            main(1, 2);
            """;
        
        var (vm, session, rootChunk) = CreateTestContext(
            source,
            fileName
        );
        
        var stopped = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        
        session.AddBreakpoint(
            new SourceLocation(fileName, 9, 0)
        );
        
        session.OnStopped += (_, _, _) => stopped.TrySetResult();

        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();
        
        var server = new DapServer(
            inStream,
            outStream,
            vm,
            session,
            rootChunk
        );
        
        var executionTask = Task.Run(async () =>
        {
            vm.MainFiber.Schedule(rootChunk);
            vm.Run();
            await vm.MainFiber.BlockUntilFinishedAsync();
            vm.Stop();
        });
        
        await stopped.Task.WaitAsync(
            TimeSpan.FromSeconds(10)
        );

        try
        {
            var stackTrace = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "stackTrace",
                new { threadId = vm.MainFiber.GetHashCode() },
                1
            );
            
            var frameId = stackTrace.GetProperty("body")
                .GetProperty("stackFrames")[0]
                .GetProperty("id")
                .GetInt32();
            
            var evaluate = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "evaluate",
                new { expression, frameId, context = "hover" },
                2
            );

            var evaluateBody = evaluate.GetProperty("body");
            
            evaluateBody.GetProperty("type")
                        .GetString()
                        .ShouldBe("Error");
            
            evaluateBody.GetProperty("variablesReference")
                .GetInt32()
                .ShouldBeGreaterThan(0);
            
            var result = evaluateBody.GetProperty("result")
                                     .GetString() ?? string.Empty;
            
            result.ShouldNotContain("Evaluation error:");
            result.ShouldNotContain("A fiber has crashed");

            var evaluateTimeTerm = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "evaluate",
                new { expression = "time.stamp.ms", frameId, context = "hover" },
                3
            );
            
            evaluateTimeTerm.GetProperty("body")
                            .GetProperty("type")
                            .GetString()
                            .ShouldBe("Number");

            var evaluateUnassignedLocal = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "evaluate",
                new { expression = "start", frameId, context = "hover" },
                4
            );
            
            evaluateUnassignedLocal.GetProperty("body")
                                   .GetProperty("type")
                                   .GetString()
                                   .ShouldBe("Nil");
            
            session.IsPaused.ShouldBeTrue();
        }
        finally
        {
            session.Continue();
            await executionTask.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

}

public partial class DapServerLifecycleTests
{
    [Test]
    public async Task Step_WithInstructionGranularity_ReturnsSuccessfulResponses()
    {
        var (vm, session, rootChunk) = CreateTestContext("val a = 1;");
        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();

        WriteDapRequest(
            inStream,
            "stepIn", new { granularity = "instruction" }, 
            seq: 1
        );
        
        WriteDapRequest(
            inStream,
            "next",
            new { granularity = "instruction" }, 
            seq: 2
        );
        
        WriteDapRequest(
            inStream,
            "disconnect",
            seq: 3
        );
        
        inStream.Position = 0;

        var server = new DapServer(
            inStream,
            outStream,
            vm,
            session,
            rootChunk
        );
        
        await server.RunAsync();

        var messages = ReadAllDapMessages(
            outStream
        );
        
        var stepInResp = messages.Find(m => m.TryGetProperty(
            "command",
            out var cmd
        ) && cmd.GetString() == "stepIn");
        
        stepInResp.GetProperty("success")
                  .GetBoolean()
                  .ShouldBeTrue();

        var nextResp = messages.Find(m => m.TryGetProperty(
            "command",
            out var cmd
        ) && cmd.GetString() == "next");
        
        nextResp.GetProperty("success")
                .GetBoolean()
                  .ShouldBeTrue();
    }

}

public partial class DapServerInspectionTests
{
    [Test]
    public async Task Scopes_WithCapturedClosureUpvalues_ExposesAndUpdatesCapturedValue()
    {
        const string fileName = "dap_upvalues.vil";
        const string source = """
            fn outer() {
                val captured = nil;
                val middle = fn() {
                    io.println(captured);
                    val inner = fn() -> captured + 1;
                    inner();
                };
                middle();
            }
            outer();
            """;
        
        var (vm, session, rootChunk) = CreateTestContext(
            source,
            fileName
        );

        using var inStream = new MemoryStream();
        using var outStream = new MemoryStream();
        
        var server = new DapServer(
            inStream,
            outStream,
            vm,
            session,
            rootChunk
        );
        
        var executionTask = Task.Run(async () =>
        {
            vm.MainFiber.Schedule(rootChunk);
            vm.Run();
            await vm.MainFiber.BlockUntilFinishedAsync();
            vm.Stop();
        });
        
        var stopped = await WaitForDapEventAsync(
            outStream,
            "stopped"
        );

        try
        {
            var stackTrace = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "stackTrace",
                new { threadId = stopped.GetProperty("body").GetProperty("threadId").GetInt32() },
                1
            );
            
            var frameId = stackTrace.GetProperty("body")
                .GetProperty("stackFrames")[0]
                .GetProperty("id")
                .GetInt32();
            
            var scopes = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "scopes",
                new { frameId },
                2
            );
            
            var scopeList = scopes.GetProperty("body")
                                  .GetProperty("scopes");
            
            var upvaluesReference = FindVariable(
                scopeList,
                "Upvalues"
            ).GetProperty("variablesReference")
             .GetInt32();
            
            upvaluesReference.ShouldBeGreaterThan(0);

            var upvalues = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "variables",
                new { variablesReference = upvaluesReference },
                3
            );
            
            var captured = FindVariable(
                upvalues.GetProperty("body")
                        .GetProperty("variables"),
                        "captured"
            );
            
            captured.GetProperty("type")
                    .GetString()
                    .ShouldBe("Nil");
            
            captured.GetProperty("variablesReference")
                    .GetInt32()
                    .ShouldBe(0);

            var setUpvalueResponse = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "setVariable",
                new
                {
                    variablesReference = upvaluesReference,
                    name = "captured",
                    value = "41"
                },
                4
            );

            setUpvalueResponse.GetProperty("body")
                .GetProperty("type")
                .GetString()
                .ShouldBe("Number");

            var updatedUpvalues = await SendDapRequestAsync(
                server,
                inStream,
                outStream,
                "variables",
                new { variablesReference = upvaluesReference },
                5
            );

            (FindVariable(
                updatedUpvalues.GetProperty("body").GetProperty("variables"),
                "captured")
                .GetProperty("value")
                .GetString() ?? string.Empty)
                .ShouldContain("41");
        }
        finally
        {
            session.Continue();
            
            await executionTask.WaitAsync(
                TimeSpan.FromSeconds(10)
            );
        }
    }
}
