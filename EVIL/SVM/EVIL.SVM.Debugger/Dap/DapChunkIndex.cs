namespace EVIL.SVM.Debugger.Dap;

using System;
using System.Collections.Concurrent;
using System.Globalization;
using EVIL.SVM.ExecutionEngine.Diagnostics;

internal sealed class DapChunkIndex
{
    private readonly ConcurrentDictionary<int, Chunk> _chunkById = new();
    private readonly ConcurrentDictionary<Chunk, int> _idByChunk = new();
    private int _nextChunkId = 1;

    public void Reset()
    {
        _chunkById.Clear();
        _idByChunk.Clear();
        _nextChunkId = 1;
    }

    public void RegisterChunkTree(Chunk root, DebuggerSession? session)
    {
        _chunkById[0] = root;
        _idByChunk[root] = 0;

        RegisterSubchunks(root);

        session?.BindBreakpoints(root);
    }

    public int GetOrRegisterChunk(Chunk chunk, Chunk? rootChunk)
    {
        if (_idByChunk.TryGetValue(chunk, out var id))
        {
            return id;
        }

        var newId = _chunkById.IsEmpty && chunk == rootChunk
            ? 0
            : _nextChunkId++;

        _chunkById[newId] = chunk;
        _idByChunk[chunk] = newId;

        for (var i = 0; i < chunk.SubChunkCount; i++)
        {
            GetOrRegisterChunk(
                chunk.SubChunks[i],
                rootChunk
            );
        }

        return newId;
    }

    public bool TryResolveMemoryLocation(
        string memoryRef,
        Chunk? rootChunk,
        DebuggerSession? session,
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
            else if (rootChunk != null)
            {
                targetChunk = FindSubChunk(rootChunk, chunkPart);
                if (targetChunk != null)
                {
                    chunkId = GetOrRegisterChunk(targetChunk, rootChunk);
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
            if (rootChunk != null)
            {
                targetChunk = FindSubChunk(rootChunk, memoryRef);

                if (targetChunk != null)
                {
                    chunkId = GetOrRegisterChunk(targetChunk, rootChunk);
                    targetOffset = 0;
                    return true;
                }
            }

            return false;
        }

        var parsedId = (int)(rawValue >> 32);
        var parsedOffset = (int)(rawValue & 0xFFFFFFFF);

        if (parsedId > 0 && _chunkById.TryGetValue(parsedId, out var chunk))
        {
            targetChunk = chunk;
            targetOffset = parsedOffset;
            chunkId = parsedId;
            return true;
        }

        if (session?.ActiveFiber?.CallStack.Peek() is ScriptStackFrame activeFrame)
        {
            var activeChunk = activeFrame.Chunk;
            var activeId = GetOrRegisterChunk(activeChunk, rootChunk);

            if (activeId > 0 && memoryRef.Length <= 10)
            {
                targetChunk = activeChunk;
                targetOffset = parsedOffset;
                chunkId = activeId;
                return true;
            }
        }

        if (rootChunk != null)
        {
            targetChunk = rootChunk;
            targetOffset = parsedOffset;
            chunkId = 0;
            return true;
        }

        return false;
    }

    private void RegisterSubchunks(Chunk parent)
    {
        for (var i = 0; i < parent.SubChunkCount; i++)
        {
            var subchunk = parent.SubChunks[i];

            if (!_idByChunk.ContainsKey(subchunk))
            {
                var id = _nextChunkId++;
                _chunkById[id] = subchunk;
                _idByChunk[subchunk] = id;

                RegisterSubchunks(subchunk);
            }
        }
    }

    private static Chunk? FindSubChunk(Chunk chunk, string name)
    {
        if (string.Equals(chunk.Name, name, StringComparison.OrdinalIgnoreCase))
        {
            return chunk;
        }

        for (var i = 0; i < chunk.SubChunkCount; i++)
        {
            var subchunk = chunk.SubChunks[i];
            if (string.Equals(subchunk.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return subchunk;
            }

            var nested = FindSubChunk(subchunk, name);

            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }
}