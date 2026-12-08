namespace EVIL.SVM.Debugger;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EVIL.Core.Diagnostics;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;
using EVIL.VM.VIK.TypeSystem;

public sealed class BreakpointManager
{
    private int _nextBreakpointId = 1;
    
    private readonly Dictionary<int, Breakpoint> _breakpoints = [];
    private readonly Dictionary<(DebugDatabase Database, int IP), List<Breakpoint>> _boundBreakpoints = new(
        new DebugLocationComparer()
    );
    private readonly HashSet<Chunk> _registeredChunks = [];

    public event Action<Breakpoint>? OnBreakpointBound;

    public Breakpoint AddBreakpoint(
        SourceLocation location,
        string? condition = null,
        string? hitCondition = null)
    {
        var normalizedLocation = location with
        {
            FilePath = NormalizePath(
                location.FilePath ?? string.Empty
            )
        };

        var bp = new Breakpoint
        {
            Id = _nextBreakpointId++,
            Location = normalizedLocation,
            Condition = condition,
            HitCondition = hitCondition,
            Enabled = true
        };

        _breakpoints[bp.Id] = bp;
        
        BindBreakpoint(bp);
        return bp;
    }

    public Breakpoint AddAddressBreakpoint(
        Chunk chunk,
        int ip,
        string? condition = null,
        string? hitCondition = null)
    {
        var location = chunk.HasDebugInfo
            ? chunk.DebugDatabase.GetLocationForIP(ip)
            : SourceLocation.None;

        var bp = new Breakpoint
        {
            Id = _nextBreakpointId++,
            Location = location,
            Condition = condition,
            HitCondition = hitCondition,
            Enabled = true,
            BoundChunk = chunk,
            BoundIP = ip,
            IsVerified = true
        };

        _breakpoints[bp.Id] = bp;

        var key = (chunk.DebugDatabase, ip);
        if (!_boundBreakpoints.TryGetValue(key, out var list))
        {
            list = [];
            _boundBreakpoints[key] = list;
        }

        if (!list.Contains(bp))
        {
            list.Add(bp);
        }

        OnBreakpointBound?.Invoke(bp);
        return bp;
    }

    public bool RemoveBreakpoint(int id)
    {
        if (_breakpoints.Remove(id, out var bp))
        {
            foreach (var (key, list) in _boundBreakpoints.ToArray())
            {
                list.Remove(bp);
                if (list.Count == 0)
                {
                    _boundBreakpoints.Remove(key);
                }
            }

            return true;
        }

        return false;
    }

    public void ClearBreakpoints(string? file = null)
    {
        if (file == null)
        {
            _breakpoints.Clear();
            _boundBreakpoints.Clear();
            
            return;
        }

        var normalizedFile = NormalizePath(file);
        
        var toRemove = _breakpoints.Values.Where(
            b => IsFileMatch(
                b.Location.FilePath ?? string.Empty,
                normalizedFile
            )
        ).Select(b => b.Id)
         .ToList();
        
        foreach (var id in toRemove)
        {
            RemoveBreakpoint(id);
        }
    }

    public IReadOnlyList<Breakpoint> GetBreakpoints()
        => [.._breakpoints.Values];

    public void BindBreakpoints(Chunk rootChunk)
    {
        RegisterChunkTree(rootChunk);

        foreach (var breakpoint in _breakpoints.Values)
        {
            if (!breakpoint.IsVerified)
            {
                BindBreakpoint(breakpoint);
            }
        }
    }

    private void RegisterChunkTree(Chunk chunk)
    {
        _registeredChunks.Add(chunk);

        for (var i = 0; i < chunk.SubChunkCount; i++)
        {
            RegisterChunkTree(chunk.SubChunks[i]);
        }
    }

    private bool BindBreakpoint(Breakpoint breakpoint)
        => TryBindBreakpoint(breakpoint, includeFunctionExitMappings: false)
           || TryBindBreakpoint(breakpoint, includeFunctionExitMappings: true);

    private bool TryBindBreakpoint(
        Breakpoint breakpoint,
        bool includeFunctionExitMappings)
    {
        var isBound = false;
        var matchingDepth = -1;
        
        foreach (var chunk in _registeredChunks.OrderByDescending(GetChunkDepth))
        {
            var chunkDepth = GetChunkDepth(chunk);
            if (matchingDepth >= 0 && chunkDepth < matchingDepth)
            {
                break;
            }

            if (TryBindBreakpoint(breakpoint, chunk, includeFunctionExitMappings))
            {
                isBound = true;
                matchingDepth = chunkDepth;
            }
        }

        return isBound;
    }

    private static int GetChunkDepth(Chunk chunk)
    {
        var depth = 0;
        
        while (chunk.Parent != null)
        {
            depth++;
            chunk = chunk.Parent;
        }

        return depth;
    }

    private bool TryBindBreakpoint(
        Breakpoint bp,
        Chunk chunk,
        bool includeFunctionExitMappings)
    {
        var chunkFile = NormalizePath(
            chunk.DebugDatabase.DefinedAt.FilePath ?? string.Empty
        );
        
        var breakpointFile = bp.Location.FilePath ?? string.Empty;
        
        if (string.IsNullOrEmpty(chunkFile) || !IsFileMatch(chunkFile, breakpointFile))
        {
            return false;
        }

        var targetIP = chunk.DebugDatabase.GetFirstIPForLine(
            bp.Location.Line,
            includeFunctionExitMappings
        );
        
        if (targetIP < 0)
        {
            return false;
        }

        var isNewlyVerified = !bp.IsVerified;
        
        if (isNewlyVerified)
        {
            bp.BoundChunk = chunk;
            bp.BoundIP = targetIP;
            bp.IsVerified = true;
        }

        var key = (chunk.DebugDatabase, targetIP);
        
        if (!_boundBreakpoints.TryGetValue(key, out var list))
        {
            list = [];
            _boundBreakpoints[key] = list;
        }

        if (list.Contains(bp))
        {
            return true;
        }

        list.Add(bp);
        
        if (isNewlyVerified)
        {
            OnBreakpointBound?.Invoke(bp);
        }

        return true;
    }

    public bool ShouldBreakAt(
        Chunk chunk,
        int ip,
        Fiber fiber,
        ScriptStackFrame frame,
        IDebuggerSession session,
        out Breakpoint? hitBreakpoint)
    {
        hitBreakpoint = null;

        if (!_boundBreakpoints.TryGetValue((chunk.DebugDatabase, ip), out var list) || list.Count == 0)
        {
            return false;
        }

        foreach (var bp in list)
        {
            if (!bp.Enabled)
            {
                continue;
            }

            bp.HitCount++;

            if (!bp.MatchesHitCondition())
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(bp.Condition))
            {
                try
                {
                    var result = session.EvaluateInFrame(frame, bp.Condition);
                    
                    switch (result.Type)
                    {
                        case DynamicValueType.Nil:
                        case DynamicValueType.Boolean when !result.Boolean:
                            continue;
                    }
                }
                catch
                {
                    /* break if eval throws. */
                }
            }

            hitBreakpoint = bp;
            return true;
        }

        return false;
    }

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }
        
        return path.Replace('\\', '/').Trim();
    }

    private static bool IsFileMatch(string path1, string path2)
    {
        if (string.Equals(path1, path2, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var name1 = Path.GetFileName(path1);
        var name2 = Path.GetFileName(path2);

        return !string.IsNullOrEmpty(name1) 
            && string.Equals(name1, name2, StringComparison.OrdinalIgnoreCase);
    }
}
