namespace EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EVIL.SVM.ExecutionEngine.Serialization;
using EVIL.SVM.ExecutionEngine;
using EVIL.Core.Diagnostics;

public sealed class DebugDatabase : IEquatable<DebugDatabase>
{
    private const string HiddenLocalName = "\0";
    
    private readonly Dictionary<int, HashSet<int>> _records = new();
    private readonly Dictionary<int, StatementDebugRecord> _statementRecords = new();
    private readonly Dictionary<int, List<int>> _lineRecords = new();
    private readonly Dictionary<int, SourceLocation> _instructionLocations = new();

    private readonly Dictionary<int, string> _parameterNames = new();
    private readonly Dictionary<int, string> _parameterDisplayNames = new();
    private readonly Dictionary<int, bool> _parameterRwStates = new();

    private readonly Dictionary<int, string> _localNames = new();
    private readonly Dictionary<int, string> _localDisplayNames = new();
    private readonly Dictionary<int, bool> _localRwStates = new();

    public SourceLocation DefinedAt { get; internal set; } = new(string.Empty, -1, 0);

    public IReadOnlyDictionary<int, StatementDebugRecord> StatementRecords 
        => _statementRecords;

    public void AddDebugRecord(SourceLocation location, int ip)
    {
        _instructionLocations[ip] = location;
        AddLineMapping(location.Line, ip);
    }

    public void AddSourceMapping(SourceLocation location, int ip)
        => AddLineMapping(location.Line, ip);

    private void AddLineMapping(int line, int ip)
    {
        if (!_records.TryGetValue(line, out var addresses))
        {
            addresses = [];
            _records.Add(line, addresses);
        }

        addresses.Add(ip);

        if (!_lineRecords.TryGetValue(line, out var list))
        {
            list = [];
            _lineRecords.Add(line, list);
        }

        if (!list.Contains(ip))
        {
            list.Add(ip);
        }
    }

    public void AddStatementRecord(
        int ip,
        SourceLocation location,
        bool isStepBoundary = true)
    {
        var record = new StatementDebugRecord(
            ip,
            location,
            isStepBoundary
        );

        _statementRecords[ip] = record;
        AddDebugRecord(location, ip);
    }

    public bool TryGetStatementAtIP(int ip, out StatementDebugRecord record)
        => _statementRecords.TryGetValue(ip, out record!);

    public int GetFirstIPForLine(int line, bool includeFunctionExitMappings = true)
    {
        if (_lineRecords.TryGetValue(line, out var ips) && ips.Count > 0)
        {
            if (includeFunctionExitMappings)
            {
                return ips[0];
            }

            foreach (var ip in ips)
            {
                var hasInstructionLocation = _instructionLocations.TryGetValue(ip, out var location)
                                          && location.Line == line;
                
                var hasStatementLocation = _statementRecords.TryGetValue(ip, out var statement)
                                        && statement.Location.Line == line;

                if (hasInstructionLocation || hasStatementLocation)
                {
                    return ip;
                }
            }

            return -1;
        }

        if (includeFunctionExitMappings
            && _records.TryGetValue(line, out var set)
            && set.Count > 0)
        {
            return set.Min();
        }

        return -1;
    }

    public IReadOnlyList<StatementDebugRecord> GetStatementsForLine(int line)
    {
        if (!_lineRecords.TryGetValue(line, out var ips))
        {
            return [];
        }

        var result = new List<StatementDebugRecord>(ips.Count);
        
        foreach (var ip in ips)
        {
            if (_statementRecords.TryGetValue(ip, out var rec))
            {
                result.Add(rec);
            }
        }

        return result;
    }

    public SourceLocation GetLocationForIP(int ip)
    {
        return TryGetLocationForIP(ip, out var location)
            ? location
            : SourceLocation.None;
    }


    private bool TryGetLocationForIP(int ip, out SourceLocation location)
    {
        if (_statementRecords.TryGetValue(ip, out var stmt))
        {
            location = stmt.Location;
            return true;
        }

        if (_instructionLocations.TryGetValue(ip, out location))
        {
            return true;
        }

        location = SourceLocation.None;
        return false;
    }

    public void SetParameterName(int id, string name, bool rw)
    {
        _parameterDisplayNames.Remove(id);
        
        if (!_parameterNames.TryAdd(id, name))
        {
            _parameterNames[id] = name;
        }

        if (!_parameterRwStates.TryAdd(id, rw))
        {
            _parameterRwStates[id] = rw;
        }
    }

    public bool RemoveParameterName(int id)
    {
        _parameterDisplayNames.Remove(id);
        _parameterRwStates.Remove(id);
        return _parameterNames.Remove(id);
    }

    public bool HasParameterNameFor(int id)
        => _parameterNames.ContainsKey(id);

    public bool TryGetParameterName(int id, out string parameterName)
        => _parameterNames.TryGetValue(id, out parameterName!);

    public bool TryGetParameterDisplayName(int id, out string displayName)
    {
        if (!_parameterNames.TryGetValue(id, out var parameterName))
        {
            displayName = string.Empty;
            return false;
        }

        if (!_parameterDisplayNames.TryGetValue(id, out displayName!))
        {
            displayName = $"parameter {parameterName}";
            _parameterDisplayNames[id] = displayName;
        }

        return true;
    }

    public bool TryGetParameterRwState(int id, out bool rw)
        => _parameterRwStates.TryGetValue(id, out rw);

    public void SetLocalName(int id, string name, bool rw)
    {
        _localDisplayNames.Remove(id);
        
        if (!_localNames.TryAdd(id, name))
        {
            _localNames[id] = name;
        }

        if (!_localRwStates.TryAdd(id, rw))
        {
            _localRwStates[id] = rw;
        }
    }

    public bool RemoveLocalName(int id)
    {
        _localDisplayNames.Remove(id);
        _localRwStates.Remove(id);
        
        return _localNames.Remove(id);
    }

    public bool HasLocalNameFor(int id)
        => TryGetLocalName(id, out _);

    public void SetLocalHidden(int id)
        => SetLocalName(id, HiddenLocalName, false);

    public bool IsLocalHidden(int id)
        => _localNames.TryGetValue(id, out var localName) 
        && localName == HiddenLocalName;

    public bool TryGetLocalName(int id, out string localName)
    {
        if (_localNames.TryGetValue(id, out localName!)
            && localName != HiddenLocalName)
        {
            return true;
        }

        localName = string.Empty;
        return false;
    }

    public bool TryGetLocalDisplayName(int id, out string displayName)
    {
        if (!TryGetLocalName(id, out var localName))
        {
            displayName = string.Empty;
            return false;
        }

        if (!_localDisplayNames.TryGetValue(id, out displayName!))
        {
            displayName = $"local {localName}";
            _localDisplayNames[id] = displayName;
        }

        return true;
    }

    public bool TryGetLocalRwState(int id, out bool rw)
        => _localRwStates.TryGetValue(id, out rw);

    public bool IsEmpty => _records.Count == 0
                           && _statementRecords.Count == 0
                           && _parameterNames.Count == 0
                           && _localNames.Count == 0
                           && DefinedAt.Line == -1;

    public void Strip()
    {
        _records.Clear();
        _statementRecords.Clear();
        _lineRecords.Clear();
        _instructionLocations.Clear();
        _parameterNames.Clear();
        _parameterDisplayNames.Clear();
        _parameterRwStates.Clear();
        _localNames.Clear();
        _localDisplayNames.Clear();
        _localRwStates.Clear();
        
        DefinedAt = new SourceLocation(string.Empty, -1, 0);
    }

    internal void RemapInstructionOffsets(
        IReadOnlyDictionary<int, int> offsetMap,
        int codeLength)
    {
        var instructionLocations = _instructionLocations
            .OrderBy(record => record.Key)
            .ToArray();
        
        var statementRecords = _statementRecords.Values
            .OrderBy(record => record.IP)
            .ToArray();
        
        var lineMappings = _records
            .SelectMany(record => record.Value.Select(ip => (record.Key, IP: ip)))
            .ToArray();

        _records.Clear();
        _statementRecords.Clear();
        _lineRecords.Clear();
        _instructionLocations.Clear();

        foreach (var (ip, location) in instructionLocations)
        {
            if (offsetMap.TryGetValue(ip, out var newIp) && (uint)newIp < (uint)codeLength)
            {
                AddDebugRecord(location, newIp);
            }
        }

        foreach (var statement in statementRecords)
        {
            if (!offsetMap.TryGetValue(statement.IP, out var newIp)
                || (uint)newIp >= (uint)codeLength
                || _statementRecords.ContainsKey(newIp))
            {
                continue;
            }

            AddStatementRecord(newIp, statement.Location, statement.IsStepBoundary);
        }

        foreach (var (line, ip) in lineMappings)
        {
            if (offsetMap.TryGetValue(ip, out var newIp) && (uint)newIp < (uint)codeLength)
            {
                AddSourceMapping(
                    new SourceLocation(
                        DefinedAt.FilePath,
                        line,
                        0
                    ),
                    newIp
                );
            }
        }
    }

    internal void Serialize(
        BinaryWriter bw,
        Action<BinaryWriter, string> writeString,
        Action<BinaryWriter, int> writeCount)
    {
        bw.Write(DefinedAt.Line);
        writeString(bw, DefinedAt.FilePath ?? string.Empty);

        writeCount(bw, _records.Count);
        foreach (var record in _records)
        {
            bw.Write(record.Key);
            writeCount(bw, record.Value.Count);

            foreach (var addr in record.Value)
                bw.Write(addr);
        }

        writeCount(bw, _statementRecords.Count);
        foreach (var (ip, stmt) in _statementRecords)
        {
            bw.Write(ip);
            bw.Write(stmt.Location.Line);
            bw.Write(stmt.Location.Column);
            bw.Write(stmt.Location.EndLine);
            bw.Write(stmt.Location.EndColumn);
            bw.Write(stmt.IsStepBoundary);
        }

        writeCount(bw, _localNames.Count);
        foreach (var localKvp in _localNames)
        {
            bw.Write(localKvp.Key);
            writeString(bw, localKvp.Value);
            bw.Write(_localRwStates[localKvp.Key]);
        }

        writeCount(bw, _parameterNames.Count);
        foreach (var paramKvp in _parameterNames)
        {
            bw.Write(paramKvp.Key);
            writeString(bw, paramKvp.Value);
            bw.Write(_parameterRwStates[paramKvp.Key]);
        }
    }

    internal void Deserialize(
        BinaryChunkReader reader,
        int parameterCount,
        int localCount,
        int codeLength)
    {
        Strip();

        var definedLine = reader.ReadInt32();
        if (definedLine < -1)
        {
            throw new ChunkDeserializationException(
                "Invalid debug definition line."
            );
        }

        var definedFile = reader.ReadString();
        
        DefinedAt = new SourceLocation(
            definedFile,
            definedLine,
            0
        );

        var recordCount = reader.ReadCount(8);
        var seenLines = new HashSet<int>();
        var firstInstructionLocations = new Dictionary<int, SourceLocation>();
        for (var i = 0; i < recordCount; i++)
        {
            var line = reader.ReadInt32();
            var addrCount = reader.ReadCount(sizeof(int));
            
            if (line < 0 || addrCount == 0 || !seenLines.Add(line))
            {
                throw new ChunkDeserializationException(
                    "Invalid or duplicate debug line record."
                );
            }

            var seenAddresses = new HashSet<int>();
            for (var j = 0; j < addrCount; j++)
            {
                var address = reader.ReadInt32();
                ValidateCodeAddress(address, codeLength);
                
                if (!seenAddresses.Add(address))
                {
                    throw new ChunkDeserializationException(
                        "Debug line record contains a duplicate code address."
                    );
                }

                var location = new SourceLocation(
                    DefinedAt.FilePath,
                    line,
                    0
                );
                
                AddSourceMapping(location, address);
                firstInstructionLocations.TryAdd(address, location);
            }
        }

        var stmtCount = reader.ReadCount(21);
        for (var i = 0; i < stmtCount; i++)
        {
            var ip = reader.ReadInt32();
            var line = reader.ReadInt32();
            var col = reader.ReadInt32();
            var endLine = reader.ReadInt32();
            var endCol = reader.ReadInt32();
            var isStep = reader.ReadBoolean();

            ValidateCodeAddress(ip, codeLength);
            if (line < 0 
                || !_records.TryGetValue(line, out var addresses)
                || !addresses.Contains(ip) 
                || _statementRecords.ContainsKey(ip))
            {
                throw new ChunkDeserializationException(
                    "Invalid or duplicate statement debug record."
                );
            }

            AddStatementRecord(
                ip,
                new SourceLocation(
                    DefinedAt.FilePath,
                    line,
                    col,
                    endLine,
                    endCol
                ),
                isStep
            );
        }

        foreach (var (ip, location) in firstInstructionLocations)
        {
            _instructionLocations.TryAdd(ip, location);
        }

        var localNameCount = reader.ReadCount(9);
        var seenLocals = new HashSet<int>();
        
        for (var i = 0; i < localNameCount; i++)
        {
            var id = reader.ReadInt32();
            var name = reader.ReadString();
            var rw = reader.ReadBoolean();
            
            if (id < 0 
                || id >= localCount 
                || !seenLocals.Add(id))
            {
                throw new ChunkDeserializationException(
                    $"Debug local name references invalid local '{id}'."
                );
            }

            SetLocalName(id, name, rw);
        }

        var paramNameCount = reader.ReadCount(9);
        var seenParameters = new HashSet<int>();
        
        for (var i = 0; i < paramNameCount; i++)
        {
            var id = reader.ReadInt32();
            var name = reader.ReadString();
            var rw = reader.ReadBoolean();
            
            if (id < 0 
                || id >= parameterCount 
                || !seenParameters.Add(id))
            {
                throw new ChunkDeserializationException(
                    $"Debug parameter name references invalid parameter '{id}'."
                );
            }

            SetParameterName(id, name, rw);
        }

        reader.EnsureFullyConsumed("debug database");

        static void ValidateCodeAddress(int address, int codeLength)
        {
            if (address < 0 || address > codeLength)
            {
                throw new ChunkDeserializationException(
                    $"Invalid debug code address '{address}'."
                );
            }
        }
    }

    public bool Equals(DebugDatabase? other)
    {
        if (ReferenceEquals(null, other))
        {
            return false;
        }
        
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        var recordsEqual = true;
        
        recordsEqual &= _records.Keys.SequenceEqual(other._records.Keys);
        
        foreach (var kvp in _records)
        {
            recordsEqual &= kvp.Value.SequenceEqual(other._records[kvp.Key]);
        }

        var stmtEqual = _statementRecords.Count == other._statementRecords.Count
                     && _statementRecords.Keys.All(k =>
                         other._statementRecords.TryGetValue(k, out var otherRecord)
                         && StatementRecordsEqual(_statementRecords[k], otherRecord)
                     );

        return recordsEqual
               && stmtEqual
               && _parameterNames.SequenceEqual(other._parameterNames)
               && _parameterRwStates.SequenceEqual(other._parameterRwStates)
               && _localNames.SequenceEqual(other._localNames)
               && _localRwStates.SequenceEqual(other._localRwStates)
               && DefinedAt.Line == other.DefinedAt.Line
               && string.Equals(
                   DefinedAt.FilePath ?? string.Empty,
                   other.DefinedAt.FilePath ?? string.Empty,
                   StringComparison.Ordinal
               );

        static bool StatementRecordsEqual(StatementDebugRecord left, StatementDebugRecord right)
            => left.IP == right.IP
            && left.Location.Line == right.Location.Line
            && left.Location.Column == right.Location.Column
            && left.Location.EndLine == right.Location.EndLine
            && left.Location.EndColumn == right.Location.EndColumn
            && left.IsStepBoundary == right.IsStepBoundary;
    }

    public override bool Equals(object? obj)
        => ReferenceEquals(this, obj)
           || obj is DebugDatabase other
           && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(
            _records,
            _statementRecords,
            _parameterNames,
            _localNames,
            DefinedAt.Line,
            DefinedAt.FilePath ?? string.Empty
        );

    public static bool operator ==(DebugDatabase? left, DebugDatabase? right)
        => Equals(left, right);

    public static bool operator !=(DebugDatabase? left, DebugDatabase? right)
        => !Equals(left, right);
}
