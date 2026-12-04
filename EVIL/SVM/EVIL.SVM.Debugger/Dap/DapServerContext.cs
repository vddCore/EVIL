namespace EVIL.SVM.Debugger.Dap;

using System;
using System.IO;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.Runtime;

internal sealed class DapServerContext
{
    private readonly DapProtocolConnection _connection;
    private readonly Action<string, string> _sendOutput;
    private TextWriter? _originalConsoleOut;
    private TextWriter? _originalConsoleError;
    private TextWriter? _redirectedConsoleOut;
    private TextWriter? _redirectedConsoleError;
    private bool _isRunning = true;

    public DapServerContext(
        DapProtocolConnection connection,
        Action<string, string> sendOutput)
    {
        _connection = connection;
        _sendOutput = sendOutput;
        Variables = new DapVariableInspector(Inspection);
    }
    public VirtualMachine? Vm { get; set; }
    public EvilRuntime? Runtime { get; set; }
    public DebuggerSession? Session { get; set; }
    public Chunk? RootChunk { get; set; }
    public TaskCompletionSource<bool>? ConfigurationDone { get; set; }
    public Task? ExecutionTask { get; set; }
    public TaskCompletionSource MainFiberExceptionHandled { get; set; } = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );
    public bool IsRunning
    {
        get => _isRunning;
        set => _isRunning = value;
    }

    public DapInspectionState Inspection { get; } = new();
    public DapVariableInspector Variables { get; }
    public DapSourceIndex Sources { get; } = new();
    public DapChunkIndex Chunks { get; } = new();

    public void SendMessage(DapProtocolMessage message)
    {
        _connection.SendMessage(message);
    }

    public void SendSuccessResponse(DapRequest request, object? body = null)
    {
        SendMessage(new DapResponse
        {
            RequestSeq = request.Seq,
            Command = request.Command,
            Success = true,
            Body = body
        });
    }

    public void SendErrorResponse(int reqSeq, string command, string message)
    {
        _connection.SendErrorResponse(reqSeq, command, message);
    }

    public void SendOutput(string category, string output)
    {
        SendMessage(new DapEvent("output", new { category, output }));
    }

    public void RedirectConsoleOutput()
    {
        _originalConsoleOut = Console.Out;
        _originalConsoleError = Console.Error;

        Console.SetOut(new DapOutputTextWriter(_sendOutput, "stdout"));
        Console.SetError(new DapOutputTextWriter(_sendOutput, "stderr"));

        _redirectedConsoleOut = Console.Out;
        _redirectedConsoleError = Console.Error;
    }

    public void RestoreConsoleOutput()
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

    public void TrackInspectionState(DebuggerSession session)
    {
        session.OnStopped += (_, _, _) => Inspection.Invalidate();
        session.OnExceptionThrown += HandleExceptionThrown;
        session.OnResumed += fiber =>
        {
            Inspection.Invalidate();
            Inspection.ExceptionByThreadId.TryRemove(fiber.GetHashCode(), out _);
        };
    }

    public void ConfigureCrashHandling(VirtualMachine vm)
    {
        vm.Scheduler.SetDefaultCrashHandler(HandleFiberCrash);
        foreach (var fiber in vm.Scheduler.Fibers.ToArray())
        {
            fiber.SetCrashHandler(HandleFiberCrash);
        }
    }

    public VirtualMachine CreateVirtualMachine()
    {
        return new VirtualMachine(HandleFiberCrash);
    }

    public void InvalidateInspectionState()
    {
        Inspection.Invalidate();
    }

    public static int GetArgumentInt(
        System.Text.Json.JsonElement? arguments,
        string name,
        int defaultValue)
    {
        return arguments.HasValue
               && arguments.Value.TryGetProperty(name, out var property)
            ? Math.Max(0, property.GetInt32())
            : defaultValue;
    }

    private void HandleFiberCrash(Fiber fiber, Exception exception)
    {
        try
        {
            if (exception is not UserUnhandledExceptionException)
            {
                Session?.PauseOnException(fiber, exception);
            }
        }
        finally
        {
            if (ReferenceEquals(fiber, Vm?.MainFiber))
            {
                MainFiberExceptionHandled.TrySetResult();
            }
        }
    }

    private void HandleExceptionThrown(Fiber fiber, Exception exception)
    {
        var exceptionContext = DapExceptionInfoBuilder.Create(exception, fiber);
        var threadId = fiber.GetHashCode();
        Inspection.ExceptionByThreadId[threadId] = exceptionContext;
        Inspection.Invalidate();

        SendMessage(new DapEvent("stopped", new
        {
            reason = "exception",
            description = exceptionContext.Details.Message,
            text = exceptionContext.Details.Message,
            threadId,
            allThreadsStopped = true
        }));
    }
}