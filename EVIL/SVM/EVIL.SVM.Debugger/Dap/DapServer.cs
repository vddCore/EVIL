namespace EVIL.SVM.Debugger.Dap;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using EVIL.Core.Diagnostics;
using EVIL.SVM.Debugger.Dap.Messages;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;
using EVIL.SVM.ExecutionEngine.Diagnostics.Disassembly;
using EVIL.SVM.Runtime;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Concurrency;
using EVIL.VM.VIK.TypeSystem;
using IDynamicValueCollection = EVIL.VM.VIK.Collections.IDynamicValueCollection;
using PropertyTable = EVIL.VM.VIK.Collections.PropertyTable;
using DynamicTable = EVIL.VM.VIK.Collections.Table;
using DynamicArray = EVIL.VM.VIK.Collections.Array;

public sealed class DapServer
{
    private readonly Stream _input;
    private readonly Stream _output;
    private readonly Lock _writeLock = new();
    private TextWriter? _originalConsoleOut;
    private TextWriter? _originalConsoleError;
    private TextWriter? _redirectedConsoleOut;
    private TextWriter? _redirectedConsoleError;
    private int _seq = 1;
    private bool _running = true;

    private VirtualMachine? _vm;
    private EvilRuntime? _runtime;
    private DebuggerSession? _session;
    private Chunk? _rootChunk;
    private TaskCompletionSource<bool>? _configurationDone;
    private Task? _executionTask;

    private readonly ConcurrentDictionary<int, ScriptStackFrame> _frameLookup = new();
    private readonly ConcurrentDictionary<int, Chunk> _chunkById = new();
    private readonly ConcurrentDictionary<Chunk, int> _idByChunk = new();
    private readonly ConcurrentDictionary<string, int> _sourceReferenceByPath = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<int, string> _sourceContentByReference = new();
    private int _nextChunkId = 1;
    private int _nextSourceReference;

    private readonly ConcurrentDictionary<int, VariableContainer> _variableReferenceLookup = new();
    private readonly Lock _variableReferenceCacheLock = new();
    private readonly Dictionary<ScriptStackFrame, Dictionary<ScopeReferenceKind, int>> _scopeReferenceCache = new(
        ReferenceEqualityComparer.Instance
    );
    private readonly Dictionary<IDynamicValueCollection, List<(VariableContainer Container, int Reference)>>
        _collectionReferenceCache = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<DapExceptionDetails, int> _exceptionReferenceCache = new(
        ReferenceEqualityComparer.Instance
    );
    private readonly ConcurrentDictionary<int, DapExceptionContext> _exceptionByThreadId = new();
    
    private int _nextFrameId = 1;
    private int _nextVarRef = 1000;
    private TaskCompletionSource _mainFiberExceptionHandled = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    private enum ScopeReferenceKind
    {
        Locals,
        Arguments,
        Upvalues,
        Globals
    }

    public DapServer(Stream input, Stream output)
    {
        _input = input;
        _output = output;
    }

    public DapServer(
        Stream input,
        Stream output,
        VirtualMachine? vm,
        DebuggerSession? session,
        Chunk? rootChunk)
        : this(input, output)
    {
        _vm = vm;
        _session = session;
        _rootChunk = rootChunk;
        
        if (vm != null)
        {
            ConfigureCrashHandling(vm);
        }

        if (session != null)
        {
            TrackInspectionState(session);
        }

        if (rootChunk != null)
        {
            RegisterChunkTree(rootChunk);
        }
    }

    public async Task RunAsync()
    {
        var reader = new StreamReader(_input, Encoding.UTF8);

        while (_running)
        {
            var header = await ReadHeaderAsync(reader);
            
            if (header == null)
            {
                break;
            }

            if (!header.TryGetValue("Content-Length", out var lengthStr) 
                || !int.TryParse(lengthStr, out var contentLength))
            {
                continue;
            }

            var buffer = new char[contentLength];
            var read = 0;
            while (read < contentLength)
            {
                var n = await reader.ReadAsync(
                    buffer, 
                    read,
                    contentLength - read
                );
                
                if (n == 0) break;
                read += n;
            }

            var json = new string(buffer, 0, read);
            
            if (string.IsNullOrWhiteSpace(json)) 
                continue;

            try
            {
                var request = JsonSerializer.Deserialize<DapRequest>(json);
                if (request != null)
                {
                    await HandleRequestAsync(request);
                }
            }
            catch (Exception ex)
            {
                SendErrorResponse(0, "error", ex.Message);
            }
        }
    }

    internal void SendOutput(string category, string output)
    {
        SendMessage(
            new DapEvent(
                "output", 
                new { category, output }
            )
        );
    }

    private static async Task<Dictionary<string, string>?> ReadHeaderAsync(StreamReader reader)
    {
        var headers = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase
        );
        
        while (true)
        {
            var line = await reader.ReadLineAsync();
            if (line == null)
            {
                return null;
            }
            
            if (string.IsNullOrEmpty(line))
            {
                break;
            }

            var parts = line.Split(':', 2);
            if (parts.Length == 2)
            {
                headers[parts[0].Trim()] = parts[1].Trim();
            }
        }
        
        return headers;
    }

    private void SendMessage(DapProtocolMessage message)
    {
        lock (_writeLock)
        {
            message.Seq = _seq++;
            
            var json = JsonSerializer.Serialize(
                message, 
                message.GetType()
            );
            
            var bytes = Encoding.UTF8.GetBytes(json);
            var header = $"Content-Length: {bytes.Length}\r\n\r\n";
            var headerBytes = Encoding.UTF8.GetBytes(header);

            _output.Write(headerBytes, 0, headerBytes.Length);
            _output.Write(bytes, 0, bytes.Length);
            _output.Flush();
        }
    }

    private void RedirectConsoleOutput()
    {
        _originalConsoleOut = Console.Out;
        _originalConsoleError = Console.Error;

        Console.SetOut(
            new DapOutputTextWriter(
                this, 
                "stdout"
            )
        );
        
        Console.SetError(
            new DapOutputTextWriter(
                this,
                "stderr"
            )
        );

        _redirectedConsoleOut = Console.Out;
        _redirectedConsoleError = Console.Error;
    }

    private void RestoreConsoleOutput()
    {
        if (_originalConsoleOut != null && ReferenceEquals(Console.Out, _redirectedConsoleOut))
        {
            Console.SetOut(_originalConsoleOut);
        }

        if (_originalConsoleError != null && ReferenceEquals(Console.Error, _redirectedConsoleError))
        {
            Console.SetError(_originalConsoleError);
        }

        _originalConsoleOut = null;
        _originalConsoleError = null;
        _redirectedConsoleOut = null;
        _redirectedConsoleError = null;
    }

    private void SendSuccessResponse(DapRequest req, object? body = null)
    {
        SendMessage(new DapResponse
        {
            RequestSeq = req.Seq,
            Command = req.Command,
            Success = true,
            Body = body
        });
    }

    private void SendErrorResponse(int reqSeq, string command, string message)
    {
        SendMessage(new DapResponse
        {
            RequestSeq = reqSeq,
            Command = command,
            Success = false,
            Message = message
        });
    }

    private async Task HandleLaunchAsync(DapRequest req)
    {
        var args = req.Arguments;
        var program = args.HasValue
                   && args.Value.TryGetProperty("program", out var progProp)
            ? progProp.GetString()
            : null;
        
        var stopOnEntry = args.HasValue
                       && args.Value.TryGetProperty("stopOnEntry", out var soeProp)
                       && soeProp.GetBoolean();

        if (string.IsNullOrEmpty(program) || !File.Exists(program))
        {
            SendErrorResponse(
                req.Seq,
                req.Command,
                $"Script file '{program}' does not exist."
            );
            
            return;
        }

        try
        {
            ResetChunkIndexes();
            InvalidateInspectionState();
            _exceptionByThreadId.Clear();
            _mainFiberExceptionHandled = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously
            );

            _vm = new VirtualMachine(HandleFiberCrash);
            _runtime = new EvilRuntime(_vm);
            _runtime.RegisterBuiltInModules();
            _runtime.RegisterBuiltInFunctions();
            _runtime.RegisterBuiltInGlobals(program);

            _session = new DebuggerSession(_vm);
            TrackInspectionState(_session);

            _session.OnStopped += (fiber, _, reason) =>
            {
                InvalidateInspectionState();

                SendMessage(
                    new DapEvent(
                        "stopped",
                        new
                        {
                            reason = reason switch
                            {
                                StopReason.Breakpoint => "breakpoint",
                                StopReason.Step => "step",
                                StopReason.Pause => "pause",
                                StopReason.Exception => "exception",
                                _ => "entry"
                            },
                            threadId = fiber.GetHashCode(),
                            allThreadsStopped = true
                        }
                    )
                );
            };

            _session.OnResumed += fiber =>
            {
                InvalidateInspectionState();

                SendMessage(
                    new DapEvent(
                        "continued",
                        new
                        {
                            threadId = fiber.GetHashCode(),
                            allThreadsContinued = true
                        }
                    )
                );
            };

            var source = await File.ReadAllTextAsync(program);
            var compiler = new Compiler();
            _rootChunk = compiler.Compile(source, program);
            RegisterChunkTree(_rootChunk);

            var vm = _vm;
            var rootChunk = _rootChunk;
            var configurationDone = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            _configurationDone = configurationDone;

            if (stopOnEntry)
            {
                _session.PauseOnEntry();
            }

            SendSuccessResponse(req);
            SendMessage(
                new DapEvent(
                    "initialized"
                )
            );

            _executionTask = Task.Run(async () =>
            {
                try
                {
                    if (!await configurationDone.Task.ConfigureAwait(false))
                    {
                        return;
                    }

                    RedirectConsoleOutput();
                    vm.MainFiber.Schedule(rootChunk);
                    vm.Run();
                    await vm.MainFiber.BlockUntilFinishedAsync();

                    if (vm.MainFiber.State == FiberState.Crashed)
                    {
                        await _mainFiberExceptionHandled.Task;
                    }

                    vm.Stop();
                    RestoreConsoleOutput();

                    InvalidateInspectionState();
                    SendMessage(new DapEvent("terminated"));
                    SendMessage(new DapEvent("exited", new { exitCode = 0 }));
                }
                finally
                {
                    RestoreConsoleOutput();
                }
            });
        }
        catch (Exception ex)
        {
            var canceledBeforeConfiguration = _configurationDone?.TrySetResult(false) == true;
            _session?.Detach();
            _vm?.Stop();
            RestoreConsoleOutput();
            InvalidateInspectionState();

            if (canceledBeforeConfiguration && _executionTask != null)
            {
                await _executionTask;
            }

            _configurationDone = null;
            _executionTask = null;
            _session = null;
            _rootChunk = null;
            _runtime = null;
            _vm = null;

            SendErrorResponse(req.Seq, req.Command, ex.Message);
        }
    }

    private async Task HandleRequestAsync(DapRequest req)
    {
        switch (req.Command)
        {
            case "initialize":
            {
                SendSuccessResponse(req, new
                {
                    supportsConfigurationDoneRequest = true,
                    supportsConditionalBreakpoints = true,
                    supportsHitConditionalBreakpoints = true,
                    supportsEvaluateForHovers = true,
                    supportsSetVariable = true,
                    supportsDisassembleRequest = true,
                    supportsInstructionBreakpoints = true,
                    supportsSteppingGranularity = true,
                    supportsExceptionInfoRequest = true
                });

                break;
            }

            case "launch":
            {
                await HandleLaunchAsync(req);
                break;
            }

            case "setBreakpoints":
            {
                var args = req.Arguments;
                var sourcePath = args?.GetProperty("source")
                                      .GetProperty("path")
                                      .GetString() ?? string.Empty;
                
                var breakpoints = new List<object>();

                if (_session != null)
                {
                    _session.BreakpointManager.ClearBreakpoints(sourcePath);

                    if (args?.TryGetProperty("breakpoints", out var bpsProp) == true)
                    {
                        foreach (var bpElem in bpsProp.EnumerateArray())
                        {
                            var line = bpElem.GetProperty("line")
                                             .GetInt32();
                            
                            var column = bpElem.TryGetProperty("column", out var colProp)
                                ? colProp.GetInt32()
                                : 0;
                            
                            var cond = bpElem.TryGetProperty("condition", out var cProp) 
                                ? cProp.GetString() 
                                : null;
                            
                            var hit = bpElem.TryGetProperty("hitCondition", out var hProp) 
                                ? hProp.GetString() 
                                : null;

                            var bpId = _session.AddBreakpoint(
                                new SourceLocation(
                                    sourcePath,
                                    line,
                                    column
                                ),
                                cond,
                                hit
                            );
                            
                            var bpObj = _session.GetBreakpoints();
                            
                            var match = bpObj.FirstOrDefault(
                                b => b.Id == bpId
                            );

                            breakpoints.Add(new
                            {
                                id = bpId,
                                verified = match?.IsVerified ?? false,
                                line = match?.Location.Line ?? line
                            });
                        }
                    }
                }

                SendSuccessResponse(
                    req,
                    new { breakpoints }
                );
                
                break;
            }

            case "configurationDone":
            {
                SendSuccessResponse(req);
                _configurationDone?.TrySetResult(true);
                break;
            }

            case "threads":
            {
                var threads = new List<object>();
                
                if (_session != null)
                {
                    var fibers = _session.GetFibers();
                    for (var i = 0; i < fibers.Count; i++)
                    {
                        threads.Add(new
                        {
                            id = fibers[i].GetHashCode(),
                            name = fibers[i] == _vm?.MainFiber 
                                              ? "MainFiber" 
                                              : $"Fiber #{i}"
                        });
                    }
                }
                SendSuccessResponse(req, new { threads });
                break;
            }

            case "stackTrace":
            {
                var stackFrames = new List<object>();
                
                var threadId = GetArgumentInt(
                    req.Arguments,
                    "threadId",
                    -1
                );
                
                _exceptionByThreadId.TryGetValue(
                    threadId,
                    out var exceptionContext
                );
                
                var hasExceptionContext = exceptionContext != null;
                
                var frames = exceptionContext?.StackFrames 
                          ?? _session?.ActiveFiber?
                                      .CallStack
                                      .ToArray(skipNativeFrames: true)
                                      .OfType<ScriptStackFrame>()
                                      .ToArray() ?? [];

                foreach (var ssf in frames)
                {
                    var fId = _nextFrameId++;
                    _frameLookup[fId] = ssf;

                    var chunkId = GetOrRegisterChunk(ssf.Chunk);
                    
                    var ip = (int)(hasExceptionContext 
                        ? ssf.PreviousOpCodeIP
                        : ssf.IP
                    );
                    
                    var addr = chunkId == 0
                        ? $"0x{ip:X4}"
                        : $"0x{((ulong)(uint)chunkId << 32) | (uint)ip:X8}";
                    
                    var location = ssf.Chunk.DebugDatabase.GetLocationForIP(ip);
                    
                    var sourcePath = string.IsNullOrEmpty(location.FilePath)
                        ? ssf.Chunk.DebugDatabase.DefinedAt.FilePath ?? string.Empty
                        : location.FilePath;

                    object source;
                    if (TryGetBuiltInSourceReference(sourcePath) is { } sourceReference)
                    {
                        source = new
                        {
                            name = GetSourceName(sourcePath),
                            sourceReference
                        };
                    }
                    else
                    {
                        source = new
                        {
                            name = GetSourceName(sourcePath),
                            path = sourcePath
                        };
                    }
                    
                    stackFrames.Add(new
                    {
                        id = fId,
                        name = ssf.Chunk.Name ?? "<anonymous>",
                        source,
                        line = location.Line > 0 ? location.Line : 1,
                        column = location.Column > 0 ? location.Column : 1,
                        instructionPointerReference = addr
                    });
                }

                SendSuccessResponse(
                    req, 
                    new
                    {
                        stackFrames, 
                        totalFrames = stackFrames.Count
                    }
                );
                
                break;
            }

            case "source":
            {
                var sourceReference = GetArgumentInt(
                    req.Arguments,
                    "sourceReference",
                    0
                );

                if (_sourceContentByReference.TryGetValue(sourceReference, out var content))
                {
                    SendSuccessResponse(req, new { content });
                }
                else
                {
                    SendErrorResponse(
                        req.Seq,
                        req.Command,
                        $"Source reference '{sourceReference}' is not available."
                    );
                }

                break;
            }

            case "exceptionInfo":
            {
                var threadId = GetArgumentInt(
                    req.Arguments,
                    "threadId",
                    -1
                );
                
                if (_exceptionByThreadId.TryGetValue(threadId, out var exceptionContext))
                {
                    SendSuccessResponse(req, new
                    {
                        exceptionId = exceptionContext.Details.TypeName,
                        description = exceptionContext.Details.Message,
                        breakMode = "unhandled",
                        details = exceptionContext.Details
                    });
                }
                else
                {
                    SendErrorResponse(
                        req.Seq,
                        req.Command,
                        "No unhandled exception is available for this thread."
                    );
                }

                break;
            }

            case "scopes":
            {
                var frameId = req.Arguments?
                                 .GetProperty("frameId")
                                 .GetInt32() ?? 0;
                
                var scopes = new List<object>();
                var session = _session;
                
                if (_frameLookup.TryGetValue(frameId, out var ssf) && session != null)
                {
                    var upvalues = session.GetFrameUpvalues(ssf);

                    var localsRef = RegisterScopeReference(
                        ssf,
                        ScopeReferenceKind.Locals,
                        VariableContainer.ForScope(
                            () => [..session.GetFrameLocals(ssf)],
                            (name, value) => session.TrySetFrameLocal(
                                ssf,
                                name,
                                value
                            ),
                            ssf
                        )
                    );
                    
                    var argsRef = RegisterScopeReference(
                        ssf,
                        ScopeReferenceKind.Arguments,
                        VariableContainer.ForScope(
                            () => [..session.GetFrameArguments(ssf)],
                            (name, value) => session.TrySetFrameArgument(
                                ssf,
                                name,
                                value
                            ),
                            ssf
                        )
                    );

                    scopes.Add(new
                    {
                        name = "Locals",
                        variablesReference = localsRef,
                        expensive = false
                    });

                    scopes.Add(new
                    {
                        name = "Arguments",
                        variablesReference = argsRef,
                        expensive = false
                    });

                    if (upvalues.Count > 0)
                    {
                        var upvaluesRef = RegisterScopeReference(
                            ssf,
                            ScopeReferenceKind.Upvalues,
                            VariableContainer.ForScope(
                                () => GetFrameUpvalueVariables(
                                    ssf,
                                    upvalues
                                ),
                                (name, value) => TrySetFrameUpvalue(
                                    ssf,
                                    upvalues,
                                    name,
                                    value
                                ),
                                ssf
                            )
                        );
                        
                        scopes.Add(new
                        {
                            name = "Upvalues",
                            variablesReference = upvaluesRef,
                            expensive = false
                        });
                    }

                    var globals = session.VirtualMachine.Global;
                    var globalsRef = RegisterScopeReference(
                        ssf,
                        ScopeReferenceKind.Globals,
                        VariableContainer.ForScope(
                            () => GetGlobalVariables(globals),
                            (name, value) => TrySetGlobalVariable(
                                globals,
                                name,
                                value
                            ),
                            ssf
                        )
                    );
                    
                    scopes.Add(new
                    {
                        name = "Globals",
                        presentationHint = "globals",
                        variablesReference = globalsRef,
                        expensive = true
                    });
                }

                SendSuccessResponse(
                    req,
                    new { scopes }
                );
                
                break;
            }

            case "variables":
            {
                var varRef = req.Arguments?
                                .GetProperty("variablesReference")
                                .GetInt32() ?? 0;
                
                var start = GetArgumentInt(
                    req.Arguments,
                    "start",
                    0
                );
                
                var count = GetArgumentInt(
                    req.Arguments,
                    "count",
                    int.MaxValue
                );
                
                var variables = new List<object>();

                if (_variableReferenceLookup.TryGetValue(varRef, out var container))
                {
                    variables.AddRange(
                        CreateVariables(
                            container,
                            start,
                            count
                        )
                    );
                }

                SendSuccessResponse(req, new { variables });
                break;
            }

            case "evaluate":
            {
                var expr = req.Arguments?
                              .GetProperty("expression")
                              .GetString() ?? "";
                
                var frameId = req.Arguments?.TryGetProperty("frameId", out var fProp) == true 
                    ? fProp.GetInt32() 
                    : 0;

                if (_session != null && _frameLookup.TryGetValue(frameId, out var ssf))
                {
                    var res = _session.EvaluateInFrame(
                        ssf,
                        expr,
                        out var evaluationException
                    );
                    
                    if (evaluationException != null)
                    {
                        var details = DapExceptionInfoBuilder.CreateEvaluationDetails(
                            evaluationException
                        );
                        
                        SendSuccessResponse(req, new
                        {
                            result = $"{details.TypeName}: {details.Message}",
                            type = details.TypeName,
                            variablesReference = RegisterVariableReference(
                                VariableContainer.ForExceptionDetails(details)
                            )
                        });
                    }
                    else
                    {
                        SendSuccessResponse(req, new
                        {
                            result = FormatVariableValue(res),
                            type = res.Type.ToString(),
                            variablesReference = RegisterValueReference(res, ssf)
                        });
                    }
                }
                else
                {
                    SendSuccessResponse(req, new
                    {
                        result = "<no frame available>",
                        variablesReference = 0
                    });
                }
                break;
            }

            case "setVariable":
            {
                var name = req.Arguments?
                    .GetProperty("name")
                    .GetString() ?? "";
                
                var valStr = req.Arguments?
                    .GetProperty("value")
                    .GetString() ?? "";
                
                var varRef = req.Arguments?
                    .GetProperty("variablesReference")
                    .GetInt32() ?? 0;

                SetVariable(req, varRef, name, valStr);
                break;
            }

            case "continue":
            {
                InvalidateInspectionState();
                _session?.Continue();
                
                SendSuccessResponse(
                    req, new { allThreadsContinued = true }
                );
                
                break;
            }

            case "next":
            {
                InvalidateInspectionState();
                
                var granularity = req.Arguments?.TryGetProperty(
                    "granularity",
                    out var gProp
                ) == true ? gProp.GetString() 
                          : null;
                
                if (string.Equals(granularity, "instruction", StringComparison.OrdinalIgnoreCase))
                {
                    _session?.StepInstruction();
                }
                else
                {
                    _session?.StepOver();
                }
                
                SendSuccessResponse(req);
                break;
            }

            case "stepIn":
            {
                InvalidateInspectionState();
                
                var granularity = req.Arguments?.TryGetProperty(
                    "granularity",
                    out var gProp
                ) == true ? gProp.GetString() 
                          : null;
                
                if (string.Equals(granularity, "instruction", StringComparison.OrdinalIgnoreCase))
                {
                    _session?.StepInstruction();
                }
                else
                {
                    _session?.StepInto();
                }
                
                SendSuccessResponse(req);
                break;
            }

            case "stepOut":
            {
                InvalidateInspectionState();
                
                _session?.StepOut();
                
                SendSuccessResponse(req);
                break;
            }

            case "pause":
            {
                _session?.Pause();
                
                SendSuccessResponse(req);
                
                break;
            }

            case "disassemble":
            {
                var args = req.Arguments;
                
                if (!args.HasValue)
                {
                    SendErrorResponse(
                        req.Seq,
                        req.Command,
                        "Arguments are required for disassemble."
                    );
                    
                    break;
                }

                var memoryRef = args.Value.TryGetProperty(
                    "memoryReference",
                    out var memProp
                ) ? memProp.GetString() ?? "" : "";
                
                var byteOffset = args.Value.TryGetProperty(
                    "offset",
                    out var offProp
                ) ? offProp.GetInt32() : 0;
                
                var instructionOffset = args.Value.TryGetProperty(
                    "instructionOffset", 
                    out var instOffProp
                ) ? instOffProp.GetInt32() : 0;
                
                var instructionCount = args.Value.TryGetProperty(
                    "instructionCount",
                    out var countProp
                ) ? countProp.GetInt32() : 50;
                
                var resolveSymbols = !args.Value.TryGetProperty(
                    "resolveSymbols",
                    out var resProp
                ) || resProp.GetBoolean();

                var refResolvable = TryResolveMemoryLocation(
                    memoryRef,
                    out var targetChunk,
                    out var baseOffset,
                    out var chunkId
                );
                
                if (!refResolvable || targetChunk == null)
                {
                    SendErrorResponse(
                        req.Seq,
                        req.Command,
                        $"Unable to resolve memory reference '{memoryRef}'."
                    );
                    
                    break;
                }

                var effectiveAddress = Math.Max(
                    0,
                    baseOffset + byteOffset
                );
                
                var disasm = targetChunk.Disassemble();
                var instructions = disasm.Instructions;
                var startIdx = disasm.IndexOf(effectiveAddress);
                
                if (startIdx < 0)
                {
                    for (var i = instructions.Count - 1; i >= 0; i--)
                    {
                        if (instructions[i].Offset <= effectiveAddress)
                        {
                            startIdx = i;
                            break;
                        }
                    }
                    
                    if (startIdx < 0)
                    {
                        startIdx = 0;
                    }
                }

                startIdx += instructionOffset;
                
                var clampedStart = Math.Max(0, startIdx);
                
                var takeCount = Math.Max(
                    0,
                    Math.Min(
                        instructionCount, 
                        instructions.Count - clampedStart
                    )
                );

                var result = new List<DisassembledInstructionDto>(takeCount);
                for (var i = clampedStart; i < clampedStart + takeCount; i++)
                {
                    var inst = instructions[i];
                    var addr = chunkId == 0 
                        ? $"0x{inst.Offset:X4}" 
                        : $"0x{((ulong)(uint)chunkId << 32) | (uint)inst.Offset:X8}";

                    var hexBytes = BitConverter.ToString(
                        inst.RawBytes.ToArray()
                    ).Replace("-", " ");

                    var operandsStr = inst.Operands.Count > 0
                        ? " " + string.Join(" ", inst.Operands.Select(o => o.FormattedText))
                        : string.Empty;

                    var annotStr = (resolveSymbols && !string.IsNullOrEmpty(inst.SymbolicAnnotation))
                        ? $"  ; {inst.SymbolicAnnotation}"
                        : string.Empty;

                    var instText = $"{inst.Mnemonic}{operandsStr}{annotStr}";

                    string? symbol = null;
                    
                    if (resolveSymbols)
                    {
                        if (inst.Offset == 0 && !string.IsNullOrEmpty(targetChunk.Name))
                        {
                            symbol = targetChunk.Name;
                        }
                        else if (!string.IsNullOrEmpty(inst.Label))
                        {
                            symbol = inst.Label;
                        }
                    }

                    SourceDto? location = null;
                    int? line = null;
                    int? column = null;
                    int? endLine = null;
                    int? endColumn = null;

                    var sourceLocation = inst.Location;

                    if (inst.Statement != null)
                    {
                        sourceLocation = inst.Statement.Location;
                        line = sourceLocation.Line;
                        column = sourceLocation.Column;
                        endLine = sourceLocation.EndLine;
                        endColumn = sourceLocation.EndColumn;
                    }
                    else if (sourceLocation.Line > 0)
                    {
                        line = sourceLocation.Line;
                        
                        column = sourceLocation.Column > 0 
                            ? sourceLocation.Column 
                            : 1;
                        
                        endLine = sourceLocation.EndLine > 0
                            ? sourceLocation.EndLine
                            : sourceLocation.Line;
                        
                        endColumn = sourceLocation.EndColumn > 0
                            ? sourceLocation.EndColumn
                            : column;
                    }

                    var sourceFile = string.IsNullOrEmpty(sourceLocation.FilePath)
                        ? targetChunk.DebugDatabase.DefinedAt.FilePath ?? string.Empty
                        : sourceLocation.FilePath;

                    if (!string.IsNullOrEmpty(sourceFile) && line > 0)
                    {
                        location = new SourceDto
                        {
                            Name = Path.GetFileName(sourceFile),
                            Path = sourceFile
                        };
                    }

                    result.Add(new DisassembledInstructionDto
                    {
                        Address = addr,
                        InstructionBytes = hexBytes,
                        Instruction = instText,
                        Symbol = symbol,
                        Location = location,
                        Line = line,
                        Column = column,
                        EndLine = endLine,
                        EndColumn = endColumn
                    });
                }

                SendSuccessResponse(req, new { instructions = result });
                break;
            }

            case "setInstructionBreakpoints":
            {
                var args = req.Arguments;
                var breakpoints = new List<object>();

                if (_session != null && args.HasValue && args.Value.TryGetProperty("breakpoints", out var bpsProp))
                {
                    foreach (var bpElem in bpsProp.EnumerateArray())
                    {
                        var instRef = bpElem.GetProperty(
                            "instructionReference"
                        ).GetString() ?? "";
                        
                        var offset = bpElem.TryGetProperty(
                            "offset", 
                            out var oProp
                        ) ? oProp.GetInt32() : 0;
                        
                        var cond = bpElem.TryGetProperty(
                            "condition",
                            out var cProp
                        ) ? cProp.GetString() : null;
                        
                        var hit = bpElem.TryGetProperty(
                            "hitCondition",
                            out var hProp
                        ) ? hProp.GetString() : null;

                        if (TryResolveMemoryLocation(
                                instRef,
                                out var targetChunk,
                                out var baseOffset,
                                out var chunkId) 
                            && targetChunk != null)
                        {
                            var targetIP = Math.Max(0, baseOffset + offset);
                            
                            var bpId = _session.AddAddressBreakpoint(
                                targetChunk,
                                targetIP,
                                cond,
                                hit
                            );
                            
                            var addr = chunkId == 0 
                                ? $"0x{targetIP:X4}" 
                                : $"0x{((ulong)(uint)chunkId << 32) | (uint)targetIP:X8}";

                            breakpoints.Add(new
                            {
                                id = bpId,
                                verified = true,
                                instructionReference = addr,
                                offset = 0
                            });
                        }
                        else
                        {
                            breakpoints.Add(new
                            {
                                id = 0,
                                verified = false,
                                instructionReference = instRef,
                                message = "Unable to resolve instruction reference address"
                            });
                        }
                    }
                }

                SendSuccessResponse(req, new { breakpoints });
                break;
            }

            case "disconnect":
            {
                var canceledBeforeConfiguration = _configurationDone?.TrySetResult(false) == true;
                InvalidateInspectionState();
                _session?.Detach();
                _vm?.Stop();
                RestoreConsoleOutput();
                _running = false;
                
                SendSuccessResponse(req);

                if (canceledBeforeConfiguration && _executionTask != null)
                {
                    await _executionTask;
                }

                break;
            }

            default:
            {
                SendErrorResponse(req.Seq, req.Command, $"Command '{req.Command}' is not supported.");
                break;
            }
        }
    }

    private void TrackInspectionState(DebuggerSession session)
    {
        session.OnStopped += (_, _, _) => InvalidateInspectionState();
        session.OnExceptionThrown += HandleExceptionThrown;
        session.OnResumed += fiber =>
        {
            InvalidateInspectionState();
            
            _exceptionByThreadId.TryRemove(
                fiber.GetHashCode(),
                out _
            );
        };
    }

    private void ConfigureCrashHandling(VirtualMachine vm)
    {
        vm.Scheduler.SetDefaultCrashHandler(HandleFiberCrash);
        foreach (var fiber in vm.Scheduler.Fibers.ToArray())
        {
            fiber.SetCrashHandler(HandleFiberCrash);
        }
    }

    private void HandleFiberCrash(Fiber fiber, Exception exception)
    {
        try
        {
            if (exception is not UserUnhandledExceptionException)
            {
                _session?.PauseOnException(fiber, exception);
            }
        }
        finally
        {
            if (ReferenceEquals(fiber, _vm?.MainFiber))
            {
                _mainFiberExceptionHandled.TrySetResult();
            }
        }
    }

    private void HandleExceptionThrown(Fiber fiber, Exception exception)
    {
        var exceptionContext = DapExceptionInfoBuilder.Create(exception, fiber);
        var threadId = fiber.GetHashCode();
        _exceptionByThreadId[threadId] = exceptionContext;
        InvalidateInspectionState();

        SendMessage(new DapEvent("stopped", new
        {
            reason = "exception",
            description = exceptionContext.Details.Message,
            text = exceptionContext.Details.Message,
            threadId,
            allThreadsStopped = true
        }));
    }

    private void InvalidateInspectionState()
    {
        _frameLookup.Clear();
        ClearVariableReferences();
    }

    private void ClearVariableReferences()
    {
        lock (_variableReferenceCacheLock)
        {
            _variableReferenceLookup.Clear();
            _scopeReferenceCache.Clear();
            _collectionReferenceCache.Clear();
            _exceptionReferenceCache.Clear();
        }
    }

    private void SetVariable(DapRequest request, int variableReference, string name, string expression)
    {
        if (!_variableReferenceLookup.TryGetValue(variableReference, out var container)
            || !TryCreateVariableSetter(container, name, out var setValue))
        {
            SendErrorResponse(
                request.Seq,
                request.Command,
                $"Variable '{name}' is not writable."
            );
            
            return;
        }

        if (_session is not { } session || container.EvaluationFrame is not { } frame)
        {
            SendErrorResponse(
                request.Seq,
                request.Command,
                "The variable's execution frame is no longer available."
            );
            
            return;
        }

        var value = session.EvaluateInFrame(frame, expression, out var evaluationException);
        if (evaluationException != null)
        {
            SendErrorResponse(
                request.Seq,
                request.Command,
                evaluationException.Message
            );
            
            return;
        }

        try
        {
            if (!setValue(value))
            {
                SendErrorResponse(
                    request.Seq,
                    request.Command,
                    $"Variable '{name}' is no longer writable."
                );
                
                return;
            }

            SendSuccessResponse(request, new
            {
                value = FormatVariableValue(value),
                type = value.Type.ToString(),
                variablesReference = RegisterValueReference(value, frame)
            });
        }
        catch (Exception exception)
        {
            SendErrorResponse(
                request.Seq,
                request.Command,
                exception.Message
            );
        }
    }

    private static bool TryCreateVariableSetter(
        VariableContainer container,
        string name,
        out Func<DynamicValue, bool> setValue)
    {
        if (container.IsScope && container.CanSetScopeVariable(name))
        {
            setValue = value => container.TrySetScopeVariable(
                name,
                value
            );
            
            return true;
        }

        if (container.Collection is { } collection
            && TryResolveCollectionKey(collection, name, out var key))
        {
            setValue = value =>
            {
                collection[key] = value;
                return true;
            };
            
            return true;
        }

        setValue = null!;
        return false;
    }

    private int RegisterVariableReference(VariableContainer container)
    {
        lock (_variableReferenceCacheLock)
        {
            if (container.ExceptionDetails is { } details)
            {
                if (_exceptionReferenceCache.TryGetValue(details, out var existingReference))
                {
                    return existingReference;
                }

                var exceptionReference = RegisterVariableReferenceCore(container);
                _exceptionReferenceCache[details] = exceptionReference;
                return exceptionReference;
            }

            return RegisterVariableReferenceCore(container);
        }
    }

    private int RegisterScopeReference(
        ScriptStackFrame frame,
        ScopeReferenceKind scopeKind,
        VariableContainer container)
    {
        lock (_variableReferenceCacheLock)
        {
            if (!_scopeReferenceCache.TryGetValue(frame, out var references))
            {
                references = new Dictionary<ScopeReferenceKind, int>();
                _scopeReferenceCache[frame] = references;
            }

            if (references.TryGetValue(scopeKind, out var existingReference))
            {
                return existingReference;
            }

            var reference = RegisterVariableReferenceCore(container);
            references[scopeKind] = reference;
            return reference;
        }
    }

    private int RegisterCollectionReference(VariableContainer container)
    {
        if (container.Collection is not { } collection)
        {
            return 0;
        }

        lock (_variableReferenceCacheLock)
        {
            if (!_collectionReferenceCache.TryGetValue(collection, out var contexts))
            {
                contexts = [];
                _collectionReferenceCache[collection] = contexts;
            }
            else
            {
                foreach (var (registeredContainer, reference) in contexts)
                {
                    if (registeredContainer.HasSameCollectionInspectionContext(container))
                    {
                        return reference;
                    }
                }
            }

            var newReference = RegisterVariableReferenceCore(container);
            contexts.Add((container, newReference));
            return newReference;
        }
    }

    private int RegisterVariableReferenceCore(VariableContainer container)
    {
        var reference = Interlocked.Increment(ref _nextVarRef) - 1;
        _variableReferenceLookup[reference] = container;
        return reference;
    }

    private int RegisterValueReference(DynamicValue value, ScriptStackFrame? evaluationFrame = null)
    {
        var collection = GetCollection(value);
        
        return collection == null
            ? 0
            : RegisterCollectionReference(
                  VariableContainer.ForCollection(
                      collection,
                      [],
                      evaluationFrame
                  )
              );
    }

    private static int GetArgumentInt(JsonElement? arguments, string name, int defaultValue)
        => arguments?.TryGetProperty(name, out var property) == true
            ? Math.Max(0, property.GetInt32())
            : defaultValue;

    private List<object> CreateVariables(VariableContainer container, int start, int count)
    {
        if (container.ExceptionDetails is { } exceptionDetails)
        {
            return CreateExceptionVariables(
                exceptionDetails,
                start,
                count
            );
        }

        var variables = new List<object>();
        foreach (var entry in EnumerateVariables(container, start, count))
        {
            var value = entry.Value;
            var collection = GetCollection(value);
            
            var isCycle = collection != null 
                       && container.ContainsCollection(collection);
            
            var valueText = FormatVariableValue(value);

            if (entry.AccessorMethodName != null)
            {
                valueText += $" (via {entry.AccessorMethodName})";
            }
            
            if (isCycle)
            {
                valueText += " (cycle)";
            }

            var variablesReference = collection == null || isCycle
                ? 0
                : RegisterCollectionReference(VariableContainer.ForCollection(
                    collection,
                    container.GetAncestorsForChild(),
                    container.EvaluationFrame));

            variables.Add(new
            {
                name = entry.Name,
                value = valueText,
                type = entry.Type ?? value.Type.ToString(),
                variablesReference
            });
        }

        return variables;
    }

    private List<object> CreateExceptionVariables(DapExceptionDetails details, int start, int count)
    {
        var members = new List<(string Name, string Value, string Type, DapExceptionDetails? Child)>
        {
            ("message", details.Message, "String", null),
            ("typeName", details.TypeName, "String", null),
            ("fullTypeName", details.FullTypeName, "String", null)
        };

        if (!string.IsNullOrEmpty(details.StackTrace))
        {
            members.Add(("stackTrace", details.StackTrace, "String", null));
        }

        for (var i = 0; i < details.InnerException.Count; i++)
        {
            var innerException = details.InnerException[i];
            
            members.Add((
                $"innerException[{i}]",
                $"{innerException.TypeName}: {innerException.Message}",
                innerException.TypeName,
                innerException
            ));
        }

        return [..members
            .Skip(start)
            .Take(count)
            .Select(object (member) => new
            {
                name = member.Name,
                value = member.Value,
                type = member.Type,
                variablesReference = member.Child == null
                    ? 0
                    : RegisterVariableReference(
                        VariableContainer.ForExceptionDetails(
                            member.Child
                        )
                    )
                }
            )
        ];
    }

    private static IEnumerable<VariableEntry> EnumerateVariables(
        VariableContainer container,
        int start,
        int count)
    {
        if (container.IsScope)
        {
            var scopeVariables = container
                .GetScopeVariables()
                .Skip(start)
                .Take(count);
            
            foreach (var variable in scopeVariables)
            {
                yield return new VariableEntry(
                    variable.Key,
                    variable.Value
                );
            }

            yield break;
        }

        if (container.Collection == null)
        {
            yield break;
        }

        var entries = EnumerateCollectionEntries(container.Collection)
            .Skip(start)
            .Take(count);
        
        foreach (var entry in entries)
        {
            yield return entry;
        }
    }

    private static IEnumerable<VariableEntry> EnumerateCollectionEntries(
        IDynamicValueCollection collection)
    {
        var propertyTable = collection as PropertyTable;
        var keys = new HashSet<DynamicValue>();

        foreach (var (key, value) in collection)
        {
            keys.Add(key);
            if (propertyTable?.ContainsGetter(key) == true && propertyTable.TryGetValue(key, out var propertyValue))
            {
                yield return new VariableEntry(
                    $"get :: {FormatCollectionEntryName(collection, key)}",
                    propertyValue,
                    propertyTable.GetGetterMethodName(key)
                );
            }
            else
            {
                yield return new VariableEntry(
                    FormatCollectionEntryName(collection, key),
                    value
                );
            }
        }

        if (propertyTable == null)
        {
            yield break;
        }

        foreach (var key in propertyTable.GetterKeys)
        {
            if (keys.Add(key) && propertyTable.TryGetValue(key, out var propertyValue))
            {
                yield return new VariableEntry(
                    $"get :: {FormatCollectionEntryName(collection, key)}",
                    propertyValue,
                    propertyTable.GetGetterMethodName(key),
                    "Getter"
                );
            }
        }

        foreach (var key in propertyTable.SetterKeys)
        {
            yield return new VariableEntry(
                $"set :: {FormatCollectionEntryName(collection, key)}",
                new DynamicValue("<unreadable>"),
                propertyTable.GetSetterMethodName(key),
                "Setter"
            );
        }
    }

    private static IDynamicValueCollection? GetCollection(DynamicValue value)
        => value.Type switch
        {
            DynamicValueType.Array => value.Array,
            DynamicValueType.Table => value.Table,
            _ => null
        };

    private static string FormatCollectionEntryName(IDynamicValueCollection collection, DynamicValue key)
        => collection is DynamicArray
            ? key.Number.ToString("0", CultureInfo.InvariantCulture)
            : FormatTableKey(key);

    private static string FormatTableKey(DynamicValue key)
    {
        var formattedKey = key.Type switch
        {
            DynamicValueType.String => JsonSerializer.Serialize(key.String),
            DynamicValueType.Number => key.Number.ToString("G", CultureInfo.InvariantCulture),
            DynamicValueType.Boolean => key.Boolean ? "true" : "false",
            DynamicValueType.Nil => "nil",
            DynamicValueType.Array => "<Array>",
            DynamicValueType.Table => "<Table>",
            _ => key.Type.ToString()
        };

        return $"[{formattedKey}]";
    }

    private static IReadOnlyList<KeyValuePair<string, DynamicValue>> GetFrameUpvalueVariables(
        ScriptStackFrame frame,
        IReadOnlyList<Upvalue> upvalues)
        => [..upvalues.Select((upvalue, index) => new KeyValuePair<string, DynamicValue>(
            frame.Chunk.TryGetUpvalueName(index, out var name) ? name : $"upvalue_{index}",
            upvalue.Get()
        ))];

    private static bool TrySetFrameUpvalue(
        ScriptStackFrame frame,
        IReadOnlyList<Upvalue> upvalues,
        string variableName,
        DynamicValue value)
    {
        for (var i = 0; i < upvalues.Count; i++)
        {
            var name = frame.Chunk.TryGetUpvalueName(i, out var upvalueName)
                ? upvalueName
                : $"upvalue_{i}";

            if (name == variableName)
            {
                upvalues[i].Set(value);
                return true;
            }
        }

        return false;
    }

    private static bool TryResolveCollectionKey(
        IDynamicValueCollection collection,
        string variableName,
        out DynamicValue resolvedKey)
    {
        var propertyTable = collection as PropertyTable;
        foreach (var (key, _) in collection)
        {
            var name = FormatCollectionEntryName(collection, key);
            if (propertyTable?.ContainsGetter(key) == true)
            {
                name = $"get :: {name}";
            }

            if (name == variableName)
            {
                resolvedKey = key;
                return true;
            }
        }

        if (propertyTable != null)
        {
            foreach (var key in propertyTable.GetterKeys)
            {
                if ($"get :: {FormatCollectionEntryName(collection, key)}" == variableName)
                {
                    resolvedKey = key;
                    return true;
                }
            }

            foreach (var key in propertyTable.SetterKeys)
            {
                if ($"set :: {FormatCollectionEntryName(collection, key)}" == variableName)
                {
                    resolvedKey = key;
                    return true;
                }
            }
        }

        resolvedKey = DynamicValue.Nil;
        return false;
    }

    private static string FormatVariableValue(DynamicValue value)
        => value.Type switch
        {
            DynamicValueType.Array => $"Array ({value.Array?.Length ?? 0})",
            DynamicValueType.Table => $"Table ({GetTableMemberCount(value.Table)})",
            DynamicValueType.Chunk => value.Extension?.ToValueString() ?? value.ToString(),
            _ => value.ToString()
        };

    private static int GetTableMemberCount(DynamicTable? table)
    {
        if (table is not PropertyTable propertyTable)
        {
            return table?.Length ?? 0;
        }

        var count = table.Length;
        foreach (var key in propertyTable.GetterKeys)
        {
            if (!propertyTable.ContainsValue(key))
            {
                count++;
            }
        }

        foreach (var key in propertyTable.SetterKeys)
        {
            count++;
        }

        return count;
    }

    private static IReadOnlyList<KeyValuePair<string, DynamicValue>> GetGlobalVariables(DynamicTable globals) 
        => [..globals.Select(entry => new KeyValuePair<string, DynamicValue>(
               FormatGlobalVariableName(entry.Key),
               entry.Value
           )
        ).OrderBy(
            entry => entry.Key,
            StringComparer.Ordinal
        )];

    private static string FormatGlobalVariableName(DynamicValue key)
        => key.Type == DynamicValueType.String
            ? key.String ?? string.Empty
            : FormatTableKey(key);

    private static bool TrySetGlobalVariable(DynamicTable globals, string variableName, DynamicValue value)
    {
        foreach (var (key, _) in globals)
        {
            if (FormatGlobalVariableName(key) == variableName)
            {
                globals[key] = value;
                return true;
            }
        }

        return false;
    }
    
    private void RegisterSubchunks(Chunk parent)
    {
        for (var i = 0; i < parent.SubChunkCount; i++)
        {
            var sub = parent.SubChunks[i];
            
            if (!_idByChunk.ContainsKey(sub))
            {
                var id = _nextChunkId++;
                _chunkById[id] = sub;
                _idByChunk[sub] = id;
                
                RegisterSubchunks(sub);
            }
        }
    }

    private void ResetChunkIndexes()
    {
        _chunkById.Clear();
        _idByChunk.Clear();
        _nextChunkId = 1;
        _sourceReferenceByPath.Clear();
        _sourceContentByReference.Clear();
        _nextSourceReference = 0;
    }

    private int? TryGetBuiltInSourceReference(string sourcePath)
    {
        const string prefix = "builtin::";
        if (!sourcePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var sourceReference = _sourceReferenceByPath.GetOrAdd(sourcePath, path =>
        {
            var resourceName = path[prefix.Length..];
            using var stream = typeof(EvilRuntime).Assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
            {
                return 0;
            }

            using var reader = new StreamReader(stream);
            var content = reader.ReadToEnd();
            var reference = Interlocked.Increment(ref _nextSourceReference);
            _sourceContentByReference[reference] = content;
            return reference;
        });

        return sourceReference > 0 ? sourceReference : null;
    }

    private static string GetSourceName(string sourcePath)
    {
        const string prefix = "builtin::";
        return sourcePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? Path.GetFileName(sourcePath[prefix.Length..])
            : Path.GetFileName(sourcePath);
    }

    private void RegisterChunkTree(Chunk root)
    {
        _chunkById[0] = root;
        _idByChunk[root] = 0;

        RegisterSubchunks(root);
        
        _session?.BindBreakpoints(root);
    }

    private int GetOrRegisterChunk(Chunk chunk)
    {
        if (_idByChunk.TryGetValue(chunk, out var id))
        {
            return id;
        }

        var newId = _chunkById.IsEmpty && chunk == _rootChunk 
            ? 0 
            : _nextChunkId++;
        
        _chunkById[newId] = chunk;
        _idByChunk[chunk] = newId;

        for (var i = 0; i < chunk.SubChunkCount; i++)
        {
            GetOrRegisterChunk(
                chunk.SubChunks[i]
            );
        }

        return newId;
    }

    private bool TryResolveMemoryLocation(
        string memoryRef,
        out Chunk? targetChunk,
        out int targetOffset,
        out int chunkId)
    {
        targetChunk = null;
        targetOffset = 0;
        chunkId = 0;

        if (string.IsNullOrWhiteSpace(memoryRef))
        {
            return false;
        }

        if (memoryRef.Contains(':'))
        {
            var parts = memoryRef.Split(':', 2);
            var chunkPart = parts[0].Trim();
            var offsetPart = parts[1].Trim();

            if (int.TryParse(chunkPart, out var parsedChunkId) 
                && _chunkById.TryGetValue(parsedChunkId, out var foundChunk))
            {
                targetChunk = foundChunk;
                chunkId = parsedChunkId;
            }
            else if (_rootChunk != null)
            {
                targetChunk = FindSubChunk(_rootChunk, chunkPart);
                if (targetChunk != null)
                {
                    chunkId = GetOrRegisterChunk(targetChunk);
                }
            }

            if (offsetPart.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                _ = int.TryParse(
                    offsetPart[2..],
                    NumberStyles.HexNumber,
                    null,
                    out targetOffset
                );
            }
            else
            {
                _ = int.TryParse(offsetPart, out targetOffset);
            }

            return targetChunk != null;
        }

        ulong rawValue;
        if (memoryRef.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (!ulong.TryParse(memoryRef[2..], NumberStyles.HexNumber, null, out rawValue))
            {
                return false;
            }
        }
        else if (!ulong.TryParse(memoryRef, out rawValue))
        {
            if (_rootChunk != null)
            {
                targetChunk = FindSubChunk(_rootChunk, memoryRef);
                
                if (targetChunk != null)
                {
                    chunkId = GetOrRegisterChunk(targetChunk);
                    targetOffset = 0;
                    return true;
                }
            }
            return false;
        }

        var parsedId = (int)(rawValue >> 32);
        var parsedOffset = (int)(rawValue & 0xFFFFFFFF);

        if (parsedId > 0 && _chunkById.TryGetValue(parsedId, out var c))
        {
            targetChunk = c;
            targetOffset = parsedOffset;
            chunkId = parsedId;
            return true;
        }

        if (_session?.ActiveFiber?.CallStack.Peek() is ScriptStackFrame activeSsf)
        {
            var activeChunk = activeSsf.Chunk;
            var activeId = GetOrRegisterChunk(activeChunk);
            
            if (activeId > 0 && memoryRef.Length <= 10)
            {
                targetChunk = activeChunk;
                targetOffset = parsedOffset;
                chunkId = activeId;
                return true;
            }
        }

        if (_rootChunk != null)
        {
            targetChunk = _rootChunk;
            targetOffset = parsedOffset;
            chunkId = 0;
            
            return true;
        }

        return false;
    }

    private static Chunk? FindSubChunk(Chunk chunk, string name)
    {
        if (string.Equals(chunk.Name, name, StringComparison.OrdinalIgnoreCase))
        {
            return chunk;
        }

        for (var i = 0; i < chunk.SubChunkCount; i++)
        {
            var sub = chunk.SubChunks[i];
            if (string.Equals(sub.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return sub;
            }
            
            var nested = FindSubChunk(sub, name);
            
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }
}
