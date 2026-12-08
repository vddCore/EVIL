namespace EVIL.SVM.Debugger;

using System;
using System.Collections.Generic;
using System.Threading;
using EVIL.Core.Diagnostics;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Concurrency;
using EVIL.VM.VIK.TypeSystem;

public sealed class DebuggerSession : IDebuggerSession
{
    private readonly ManualResetEventSlim _resumeEvent = new(false);

    private StepMode _stepMode = StepMode.None;
    private int _stepStartDepth;
    private SourceLocation _stepStartLocation = SourceLocation.None;
    private Chunk? _stepStartChunk;
    private Fiber? _stepTargetFiber;
    private Breakpoint? _activeBreakpoint;
    private ScriptStackFrame? _breakpointFrame;
    private int _breakpointIP = -1;
    private volatile Fiber? _activeFiber;
    private volatile bool _pauseRequested;
    private int _pauseReason = (int)StopReason.Pause;
    private volatile bool _isPaused;
    private volatile bool _isAllFibersFrozen = true;
    
    public event Action<Fiber, ScriptStackFrame, StopReason>? OnStopped;
    public event Action<Fiber>? OnResumed;
    public event Action<Fiber, Exception>? OnExceptionThrown;
    
    public event Action<Breakpoint>? OnBreakpointBound
    {
        add => BreakpointManager.OnBreakpointBound += value;
        remove => BreakpointManager.OnBreakpointBound -= value;
    }

    event Action<IBreakpoint>? IDebuggerSession.OnBreakpointBound
    {
        add
        {
            if (value != null)
            {
                BreakpointManager.OnBreakpointBound += value;
            }
        }
        
        remove { }
    }

    public VirtualMachineBase VirtualMachine { get; }
    public BreakpointManager BreakpointManager { get; } = new();

    public Fiber? ActiveFiber
    {
        get => _activeFiber;
        set
        {
            if (_activeFiber == value)
            {
                return;
            }

            _activeFiber = value;
            VirtualMachine.Scheduler.Wake();
        }
    }

    public bool IsPaused => _isPaused;
    public bool IsAllFibersFrozen
    {
        get => _isAllFibersFrozen;
        set
        {
            if (_isAllFibersFrozen == value)
            {
                return;
            }

            _isAllFibersFrozen = value;
            VirtualMachine.Scheduler.Wake();
        }
    }

    public DebuggerSession(VirtualMachineBase vm)
    {
        VirtualMachine = vm;
        VirtualMachine.DebuggerSession = this;
    }

    public int AddBreakpoint(
        SourceLocation location,
        string? condition = null,
        string? hitCondition = null)
    {
        var bp = BreakpointManager.AddBreakpoint(
            location,
            condition,
            hitCondition
        );
        
        return bp.Id;
    }


    public int AddAddressBreakpoint(
        Chunk chunk,
        int ip,
        string? condition = null,
        string? hitCondition = null)
    {
        var bp = BreakpointManager.AddAddressBreakpoint(
            chunk,
            ip,
            condition,
            hitCondition
        );

        return bp.Id;
    }

    public bool RemoveBreakpoint(int breakpointId)
        => BreakpointManager.RemoveBreakpoint(breakpointId);

    public IReadOnlyList<Breakpoint> GetBreakpoints()
        => BreakpointManager.GetBreakpoints();

    IReadOnlyList<IBreakpoint> IDebuggerSession.GetBreakpoints()
        => BreakpointManager.GetBreakpoints();

    public void BindBreakpoints(Chunk chunk)
        => BreakpointManager.BindBreakpoints(chunk);

    public void Continue()
    {
        _stepMode = StepMode.None;
        _stepTargetFiber = null;
        
        ResumeExecution();
    }

    public void StepInto()
    {
        var targetFiber = ActiveFiber ?? VirtualMachine.MainFiber;
        var top = targetFiber.CallStack.Count > 0 
            ? targetFiber.CallStack.Peek() as ScriptStackFrame 
            : null;

        _stepTargetFiber = targetFiber;
        _stepStartDepth = targetFiber.CallStack.Count;
        
        _stepStartLocation = top != null
            ? top.Chunk.DebugDatabase.GetLocationForIP((int)top.IP)
            : SourceLocation.None;
        
        _stepStartChunk = top?.Chunk;
        _stepMode = StepMode.StepInto;

        ResumeExecution();
    }

    public void StepOver()
    {
        var targetFiber = ActiveFiber 
                       ?? VirtualMachine.MainFiber;
        
        var top = targetFiber.CallStack.Count > 0 
            ? targetFiber.CallStack.Peek() as ScriptStackFrame 
            : null;

        _stepTargetFiber = targetFiber;
        _stepStartDepth = targetFiber.CallStack.Count;
        
        _stepStartLocation = top != null
            ? top.Chunk.DebugDatabase.GetLocationForIP((int)top.IP)
            : SourceLocation.None;
        
        _stepStartChunk = top?.Chunk;
        _stepMode = StepMode.StepOver;

        ResumeExecution();
    }

    public void StepOut()
    {
        var targetFiber = ActiveFiber
                       ?? VirtualMachine.MainFiber;

        _stepTargetFiber = targetFiber;
        _stepStartDepth = targetFiber.CallStack.Count;
        _stepStartChunk = null;
        _stepStartLocation = SourceLocation.None;
        _stepMode = StepMode.StepOut;

        ResumeExecution();
    }

    public void StepInstruction()
    {
        _stepTargetFiber = ActiveFiber 
                        ?? VirtualMachine.MainFiber;
        
        _stepMode = StepMode.StepInstruction;

        ResumeExecution();
    }

    public void Pause()
    {
        RequestPause(StopReason.Pause);
    }

    public SourceLocation GetLocationForFrame(ScriptStackFrame frame, int ip)
    {
        if (_isPaused
            && ReferenceEquals(_breakpointFrame, frame)
            && _breakpointIP == ip
            && _activeBreakpoint?.Location.Line > 0)
        {
            return _activeBreakpoint!.Location;
        }

        return frame.Chunk.DebugDatabase.GetLocationForIP(ip);
    }

    public void PauseOnEntry()
    {
        RequestPause(StopReason.Entry);
    }

    private void RequestPause(StopReason reason)
    {
        Volatile.Write(ref _pauseReason, (int)reason);
        _pauseRequested = true;
    }

    public void Detach()
    {
        _stepMode = StepMode.None;
        BreakpointManager.ClearBreakpoints();
        VirtualMachine.DebuggerSession = null;
        
        ResumeExecution();
    }

    private void ResumeExecution()
    {
        _isPaused = false;
        _resumeEvent.Set();
        
        VirtualMachine.Scheduler.Wake();
    }

    public bool ShouldBreakAt(
        Fiber fiber,
        ScriptStackFrame frame,
        int ip,
        OpCode opCode,
        out StopReason reason)
    {
        reason = StopReason.Step;
        
        if (!_isPaused)
        {
            _activeBreakpoint = null;
            _breakpointFrame = null;
            _breakpointIP = -1;
        }

        var isBuiltIn = frame.Chunk.DebugDatabase.DefinedAt.FilePath?.StartsWith(
            "builtin::",
            StringComparison.OrdinalIgnoreCase
        ) == true;
        
        if (isBuiltIn)
        {
            return false;
        }

        if (_pauseRequested)
        {
            _pauseRequested = false;
            reason = (StopReason)Volatile.Read(ref _pauseReason);
            return true;
        }

        var shouldBreak = BreakpointManager.ShouldBreakAt(
            frame.Chunk,
            ip,
            fiber,
            frame,
            this,
            out var hitBreakpoint
        );
        
        if (shouldBreak)
        {
            _activeBreakpoint = hitBreakpoint;
            _breakpointFrame = frame;
            _breakpointIP = ip;
            
            reason = StopReason.Breakpoint;
            return true;
        }

        if (_stepMode == StepMode.None)
        {
            return false;
        }

        if (_stepTargetFiber != null && _stepTargetFiber != fiber)
        {
            return false;
        }

        var currentDepth = fiber.CallStack.Count;
        var currentLocation = frame.Chunk.DebugDatabase.GetLocationForIP(ip);
        var currentLine = currentLocation.Line;
        var currentChunk = frame.Chunk;

        switch (_stepMode)
        {
            case StepMode.StepInstruction:
            {
                reason = StopReason.Step;
                return true;
            }

            case StepMode.StepInto:
            {
                if (currentLine > 0 
                    && (currentLine != _stepStartLocation.Line
                        || currentChunk != _stepStartChunk 
                        || currentDepth != _stepStartDepth))
                {
                    reason = StopReason.Step;
                    return true;
                }
                
                break;
            }

            case StepMode.StepOver:
            {
                if (currentDepth < _stepStartDepth && currentLine > 0)
                {
                    reason = StopReason.Step;
                    return true;
                }

                if (currentDepth == _stepStartDepth)
                {
                    if (currentChunk != _stepStartChunk 
                        || (currentLine > 0 && currentLine != _stepStartLocation.Line))
                    {
                        reason = StopReason.Step;
                        return true;
                    }
                }
                
                break;
            }

            case StepMode.StepOut:
            {
                if (currentDepth < _stepStartDepth && currentLine > 0)
                {
                    reason = StopReason.Step;
                    return true;
                }
                
                break;
            }
        }

        return false;
    }

    public void OnBreakEncountered(
        Fiber fiber, 
        ScriptStackFrame frame,
        int ip,
        OpCode opCode,
        StopReason reason)
    {
        ActiveFiber = fiber;
        
        _stepMode = StepMode.None;
        _isPaused = true;
        _resumeEvent.Reset();

        OnStopped?.Invoke(fiber, frame, reason);

        _resumeEvent.Wait();

        _activeBreakpoint = null;
        _breakpointFrame = null;
        _breakpointIP = -1;

        _isPaused = false;
        OnResumed?.Invoke(fiber);
    }

    public void NotifyException(Fiber fiber, Exception exception)
    {
        OnExceptionThrown?.Invoke(fiber, exception);
    }

    public void PauseOnException(Fiber fiber, Exception exception)
    {
        ActiveFiber = fiber;
        _stepMode = StepMode.None;
        
        var wasAllFibersFrozen = IsAllFibersFrozen;
        IsAllFibersFrozen = true;

        _isPaused = true;
        _resumeEvent.Reset();

        try
        {
            NotifyException(fiber, exception);
            _resumeEvent.Wait();
        }
        finally
        {
            _isPaused = false;
            IsAllFibersFrozen = wasAllFibersFrozen;
            
            OnResumed?.Invoke(fiber);
        }
    }

    public IReadOnlyList<Fiber> GetFibers()
        => VirtualMachine.Scheduler.Fibers.ToArray();

    public CallStack GetCallStack(Fiber fiber)
        => fiber.CallStack;

    public IReadOnlyDictionary<string, DynamicValue> GetFrameLocals(ScriptStackFrame frame)
    {
        var result = new Dictionary<string, DynamicValue>();
        
        if (frame.Locals == null)
            return result;

        for (var i = 0; i < frame.Locals.Length; i++)
        {
            if (frame.Chunk.DebugDatabase.IsLocalHidden(i))
            {
                continue;
            }

            var name = frame.Chunk.DebugDatabase.TryGetLocalName(i, out var n) ? n : $"local_{i}";
            result[name] = frame.Locals[i];
        }

        return result;
    }

    public IReadOnlyDictionary<string, DynamicValue> GetFrameArguments(ScriptStackFrame frame)
    {
        var result = new Dictionary<string, DynamicValue>();
        var startIndex = frame.Chunk.IsSelfAware ? 1 : 0;

        if (frame.Chunk.IsSelfAware && frame.Arguments.Length > 0)
        {
            result["self"] = frame.Arguments[0];
        }

        for (var i = startIndex; i < frame.Arguments.Length; i++)
        {
            var name = frame.Chunk.DebugDatabase.TryGetParameterName(i, out var n) ? n : $"arg_{i}";
            result[name] = frame.Arguments[i];
        }

        return result;
    }

    public IReadOnlyList<Upvalue> GetFrameUpvalues(ScriptStackFrame frame)
        => frame.Upvalues ?? [];

    public DynamicValue EvaluateInFrame(ScriptStackFrame frame, string expression)
        => EvaluateInFrame(frame, expression, out _);

    public DynamicValue EvaluateInFrame(
        ScriptStackFrame frame,
        string expression,
        out Exception? evaluationException)
    {
        evaluationException = null;
        var paramNames = new List<string>();
        var paramValues = new List<DynamicValue>();

        if (frame.Chunk.IsSelfAware && frame.Arguments.Length > 0)
        {
            paramNames.Add("self");
            paramValues.Add(frame.Arguments[0]);
        }

        var argStartIndex = frame.Chunk.IsSelfAware ? 1 : 0;
        
        for (var i = argStartIndex; i < frame.Arguments.Length; i++)
        {
            var hasParameterName = frame.Chunk.DebugDatabase.TryGetParameterName(
                i,
                out var parameterName
            );
            
            if (hasParameterName)
            {
                if (!paramNames.Contains(parameterName))
                {
                    paramNames.Add(parameterName);
                    paramValues.Add(frame.Arguments[i]);
                }
            }
        }

        if (frame.Locals != null)
        {
            for (var i = 0; i < frame.Locals.Length; i++)
            {
                if (frame.Chunk.DebugDatabase.TryGetLocalName(i, out var lName))
                {
                    if (!paramNames.Contains(lName))
                    {
                        paramNames.Add(lName);
                        paramValues.Add(frame.Locals[i]);
                    }
                }
            }
        }

        string evalSource;
        if (paramNames.Count > 0)
        {
            var paramList = string.Join(", ", paramNames);
            evalSource = $"ret (fn({paramList}) -> ({expression.TrimEnd(';')}))(*);";
        }
        else
        {
            evalSource = $"ret ({expression.TrimEnd(';')});";
        }

        Fiber? tempFiber = null;
        Exception? tempFiberException = null;

        try
        {
            var compiler = new Compiler();
            var chunk = compiler.Compile(evalSource, "<eval>");

            tempFiber = VirtualMachine.Scheduler.CreateFiber(
                immunized: true,
                crashHandler: (_, exception) => tempFiberException = exception
            );
            
            tempFiber.SuppressDebuggerExceptionBreak = true;
            
            VirtualMachine.Scheduler.RemoveFiber(
                tempFiber
            );
            
            tempFiber.Schedule(
                chunk,
                resumeImmediately: false, 
                [..paramValues]
            );
            
            tempFiber.Resume(
                enqueueForExecution: false
            );

            while (tempFiber.State == FiberState.Running)
            {
                tempFiber.Step();
            }

            if (tempFiberException != null)
            {
                evaluationException = tempFiberException;
                return CreateEvaluationError(tempFiberException);
            }

            var result = tempFiber.EvaluationStack.Count > 0 
                ? tempFiber.EvaluationStack.Pop()
                : DynamicValue.Nil;

            return result;
        }
        catch (Exception ex)
        {
            evaluationException = ex;
            return CreateEvaluationError(ex);
        }
        finally
        {
            if (tempFiber != null)
            {
                VirtualMachine.Scheduler.RemoveFiber(
                    tempFiber
                );
            }
        }
    }

    private static DynamicValue CreateEvaluationError(Exception exception)
        => new($"<Evaluation error: {exception.GetType().Name}: {exception.Message}>");

    public void SetFrameLocal(ScriptStackFrame frame, string variableName, DynamicValue value)
    {
        var wasLocalSet = TrySetFrameLocal(frame, variableName, value)
                       || TrySetFrameArgument(frame, variableName, value);
        
        if (wasLocalSet)
        {
            return;
        }

        VirtualMachine.Global[variableName] = value;
    }

    public bool TrySetFrameLocal(ScriptStackFrame frame, string variableName, DynamicValue value)
    {
        if (frame.Locals == null)
        {
            return false;
        }

        for (var i = 0; i < frame.Locals.Length; i++)
        {
            if (frame.Chunk.DebugDatabase.IsLocalHidden(i))
            {
                continue;
            }

            var name = frame.Chunk.DebugDatabase.TryGetLocalName(i, out var localName)
                ? localName
                : $"local_{i}";

            if (name == variableName)
            {
                frame.Locals[i] = value;
                return true;
            }
        }

        return false;
    }

    public bool TrySetFrameArgument(
        ScriptStackFrame frame,
        string variableName,
        DynamicValue value)
    {
        if (frame.Chunk.IsSelfAware
            && frame.Arguments.Length > 0
            && variableName == "self")
        {
            frame.Arguments[0] = value;
            return true;
        }

        var argStartIndex = frame.Chunk.IsSelfAware ? 1 : 0;
        
        for (var i = argStartIndex; i < frame.Arguments.Length; i++)
        {
            var name = frame.Chunk.DebugDatabase.TryGetParameterName(i, out var parameterName)
                ? parameterName
                : $"arg_{i}";

            if (name == variableName)
            {
                frame.Arguments[i] = value;
                return true;
            }
        }

        return false;
    }
}
