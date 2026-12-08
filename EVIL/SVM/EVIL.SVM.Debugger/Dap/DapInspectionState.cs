namespace EVIL.SVM.Debugger.Dap;

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using EVIL.SVM.Debugger;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using IDynamicValueCollection = EVIL.VM.VIK.Collections.IDynamicValueCollection;

internal sealed class DapInspectionState
{
    private readonly ConcurrentDictionary<int, VariableContainer> _variableReferenceLookup = new();
    private readonly Lock _variableReferenceCacheLock = new();
    private readonly Dictionary<ScriptStackFrame, int> _frameIdCache = new(
        ReferenceEqualityComparer.Instance
    );
    private readonly Dictionary<ScriptStackFrame, Dictionary<DapScopeReferenceKind, int>> _scopeReferenceCache = new(
        ReferenceEqualityComparer.Instance
    );
    private readonly Dictionary<IDynamicValueCollection, List<(VariableContainer Container, int Reference)>>
        _collectionReferenceCache = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<DapExceptionDetails, int> _exceptionReferenceCache = new(
        ReferenceEqualityComparer.Instance
    );
    private int _nextFrameId = 1;
    private int _nextVariableReference = 1000;

    public ConcurrentDictionary<int, ScriptStackFrame> FrameLookup { get; } = new();
    public ConcurrentDictionary<int, DapExceptionContext> ExceptionByThreadId { get; } = new();

    public int RegisterFrame(ScriptStackFrame frame)
    {
        lock (_variableReferenceCacheLock)
        {
            if (_frameIdCache.TryGetValue(frame, out var existingFrameId))
            {
                return existingFrameId;
            }

            var frameId = _nextFrameId++;
            FrameLookup[frameId] = frame;
            _frameIdCache[frame] = frameId;
            return frameId;
        }
    }

    public ScriptStackFrame? GetFrame(int frameId)
    {
        return FrameLookup.TryGetValue(frameId, out var frame)
            ? frame
            : null;
    }

    public bool TryGetVariableReference(
        int reference,
        [NotNullWhen(true)] out VariableContainer? container)
    {
        return _variableReferenceLookup.TryGetValue(reference, out container);
    }

    public void Invalidate()
    {
        lock (_variableReferenceCacheLock)
        {
            FrameLookup.Clear();
            _frameIdCache.Clear();
            _variableReferenceLookup.Clear();
            _scopeReferenceCache.Clear();
            _collectionReferenceCache.Clear();
            _exceptionReferenceCache.Clear();
        }
    }

    public int RegisterVariableReference(VariableContainer container)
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

    public int RegisterScopeReference(
        ScriptStackFrame frame,
        DapScopeReferenceKind scopeKind,
        VariableContainer container)
    {
        lock (_variableReferenceCacheLock)
        {
            if (!_scopeReferenceCache.TryGetValue(frame, out var references))
            {
                references = new Dictionary<DapScopeReferenceKind, int>();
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

    public int RegisterCollectionReference(VariableContainer container)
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
        var reference = Interlocked.Increment(ref _nextVariableReference) - 1;
        _variableReferenceLookup[reference] = container;
        return reference;
    }
}