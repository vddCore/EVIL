namespace EVIL.SVM.Debugger.Dap.Handlers;

using System;
using System.IO;
using System.Threading.Tasks;
using EVIL.SVM.Debugger.Dap.Messages;
using EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;
using EVIL.SVM.Runtime;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Concurrency;

[DapRequestHandler("launch")]
internal sealed class LaunchRequestHandler : IDapRequestHandler
{
    public async Task HandleAsync(DapRequest request, DapServerContext context)
    {
        var args = request.Arguments;
        var program = args.HasValue
                   && args.Value.TryGetProperty("program", out var programProperty)
            ? programProperty.GetString()
            : null;
        var stopOnEntry = args.HasValue
                       && args.Value.TryGetProperty("stopOnEntry", out var stopOnEntryProperty)
                       && stopOnEntryProperty.GetBoolean();

        if (string.IsNullOrEmpty(program) || !File.Exists(program))
        {
            context.SendErrorResponse(
                request.Seq,
                request.Command,
                $"Script file '{program}' does not exist."
            );
            return;
        }

        try
        {
            context.Chunks.Reset();
            context.Sources.Reset();
            context.InvalidateInspectionState();
            context.Inspection.ExceptionByThreadId.Clear();
            context.MainFiberExceptionHandled = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously
            );

            context.Vm = context.CreateVirtualMachine();
            context.Runtime = new EvilRuntime(context.Vm);
            context.Runtime.RegisterBuiltInModules();
            context.Runtime.RegisterBuiltInFunctions();
            context.Runtime.RegisterBuiltInGlobals(program);

            context.Session = new DebuggerSession(context.Vm);
            context.TrackInspectionState(context.Session);

            context.Session.OnStopped += (fiber, _, reason) =>
            {
                context.InvalidateInspectionState();
                context.SendMessage(new DapEvent("stopped", new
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
                }));
            };

            context.Session.OnResumed += fiber =>
            {
                context.InvalidateInspectionState();
                context.SendMessage(new DapEvent("continued", new
                {
                    threadId = fiber.GetHashCode(),
                    allThreadsContinued = true
                }));
            };

            var source = await File.ReadAllTextAsync(program);
            var compiler = new Compiler();
            context.RootChunk = compiler.Compile(source, program);
            context.Chunks.RegisterChunkTree(context.RootChunk, context.Session);

            var vm = context.Vm;
            var rootChunk = context.RootChunk;
            var session = context.Session;
            var configurationDone = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            context.ConfigurationDone = configurationDone;

            if (stopOnEntry)
            {
                session.PauseOnEntry();
            }

            context.SendSuccessResponse(request);
            context.SendMessage(new DapEvent("initialized"));

            context.ExecutionTask = Task.Run(async () =>
            {
                try
                {
                    if (!await configurationDone.Task.ConfigureAwait(false))
                    {
                        return;
                    }

                    context.RedirectConsoleOutput();
                    vm.MainFiber.Schedule(rootChunk);
                    vm.Run();
                    await vm.MainFiber.BlockUntilFinishedAsync();

                    if (vm.MainFiber.State == FiberState.Crashed)
                    {
                        await context.MainFiberExceptionHandled.Task;
                    }

                    vm.Stop();
                    context.RestoreConsoleOutput();

                    context.InvalidateInspectionState();
                    context.SendMessage(new DapEvent("terminated"));
                    context.SendMessage(new DapEvent("exited", new { exitCode = 0 }));
                }
                finally
                {
                    context.RestoreConsoleOutput();
                }
            });
        }
        catch (Exception exception)
        {
            var canceledBeforeConfiguration = context.ConfigurationDone?.TrySetResult(false) == true;
            context.Session?.Detach();
            context.Vm?.Stop();
            context.RestoreConsoleOutput();
            context.InvalidateInspectionState();

            if (canceledBeforeConfiguration && context.ExecutionTask != null)
            {
                await context.ExecutionTask;
            }

            context.ConfigurationDone = null;
            context.ExecutionTask = null;
            context.Session = null;
            context.RootChunk = null;
            context.Runtime = null;
            context.Vm = null;

            context.SendErrorResponse(request.Seq, request.Command, exception.Message);
        }
    }
}