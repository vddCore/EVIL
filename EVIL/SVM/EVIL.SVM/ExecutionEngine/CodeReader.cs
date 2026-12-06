namespace EVIL.SVM.ExecutionEngine;

using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Fusion;

public sealed class CodeReader
{
    private byte[] _memory;
    private ExecutionPlan? _executionPlan;
    private DecodedExecutionOperation? _currentOperation;
    private DecodedExecutionInstruction? _currentInstruction;
    private int _nextOperandIndex;
    
    internal bool UsesFusedExecutionPlan 
        => _executionPlan?.HasFusion == true;
    
    public long IP { get; internal set; }
    public long Length { get; private set; }

    public CodeReader(byte[] memory)
    {
        _memory = memory;
        Length = memory.Length;
        IP = 0;
    }

    public void Reset(byte[] memory)
    {
        _memory = memory;
        _executionPlan = null;
        _currentOperation = null;
        _currentInstruction = null;
        _nextOperandIndex = 0;
        
        Length = memory.Length;
        IP = 0;
    }

    internal void Reset(byte[] memory, ExecutionPlan executionPlan)
    {
        _memory = memory;
        _executionPlan = executionPlan;
        _currentOperation = null;
        _currentInstruction = null;
        _nextOperandIndex = 0;
        
        Length = memory.Length;
        IP = 0;
    }

    public OpCode PeekOpCode()
        => _executionPlan is null
            ? (OpCode)_memory[IP]
            : _executionPlan.Operations[_executionPlan.GetOperationIndex(checked((int)IP))]
                .GetSourceInstruction(checked((int)IP))
                .OpCode;

    internal OpCode FetchOpCode()
    {
        if (_executionPlan is null)
        {
            return (OpCode)ReadByte();
        }

        var operationIndex = _executionPlan.GetOperationIndex(checked((int)IP));
        _currentOperation = _executionPlan.Operations[operationIndex];
        _currentInstruction = _currentOperation.GetSourceInstruction(checked((int)IP));
        _nextOperandIndex = 0;
        
        IP = _currentInstruction.ByteEnd;
        return _currentInstruction.OpCode;
    }

    internal DecodedExecutionOperation? PeekExecutionOperation()
        => _executionPlan?.Operations[_executionPlan.GetOperationIndex(checked((int)IP))];

    internal DecodedExecutionOperation? FetchFusedOperation()
    {
        var operation = PeekExecutionOperation();
        if (operation is null
            || operation.Kind == ExecutionOperationKind.Bytecode
            || IP != operation.ByteOffset)
        {
            return null;
        }

        _currentOperation = operation;
        _currentInstruction = operation.SourceInstructions[0];
        _nextOperandIndex = 0;
        IP = _currentInstruction.ByteEnd;
        return operation;
    }

    internal void UseExecutionPlan(ExecutionPlan executionPlan)
    {
        var instructionPointer = IP;
        _executionPlan = executionPlan;
        _currentOperation = null;
        _currentInstruction = null;
        _nextOperandIndex = 0;
        
        executionPlan.GetOperationIndex(checked((int)instructionPointer));
        IP = instructionPointer;
    }

    internal void AdvanceFusedOperation(
        DecodedExecutionOperation operation,
        int sourceInstructionIndex)
    {
        _currentOperation = operation;
        _currentInstruction = operation.SourceInstructions[sourceInstructionIndex];
        _nextOperandIndex = 0;
        
        IP = _currentInstruction.ByteEnd;
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte ReadByte()
    {
        if (_executionPlan is null)
        {
            return _memory[IP++];
        }

        var value = ReadDecodedOperand();
        return value switch
        {
            byte byteValue => byteValue,
            sbyte signedByteValue => unchecked((byte)signedByteValue),
            bool booleanValue => booleanValue ? (byte)1 : (byte)0,
            Enum enumValue => Convert.ToByte(enumValue),
            _ => Convert.ToByte(value)
        };
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ReadBoolean()
        => _executionPlan is null
            ? _memory[IP++] != 0
            : Convert.ToBoolean(ReadDecodedOperand());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ReadInt32()
    {
        if (_executionPlan is not null)
        {
            return Convert.ToInt32(ReadDecodedOperand());
        }

        var value = BinaryPrimitives.ReadInt32LittleEndian(_memory.AsSpan((int)IP, sizeof(int)));
        IP += sizeof(int);
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long ReadInt64()
    {
        if (_executionPlan is not null)
        {
            return Convert.ToInt64(ReadDecodedOperand());
        }

        var value = BinaryPrimitives.ReadInt64LittleEndian(_memory.AsSpan((int)IP, sizeof(long)));
        IP += sizeof(long);
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double ReadDouble()
        => _executionPlan is null
            ? BitConverter.Int64BitsToDouble(ReadInt64())
            : Convert.ToDouble(ReadDecodedOperand());

    public void JumpRelative(long offset)
    {
        var target = checked(IP + offset);
        SetInstructionPointer(target);
    }

    public void JumpAbsolute(long address)
        => SetInstructionPointer(address);

    internal int ReadBranchTargetOperationIndex()
    {
        if (_currentInstruction is null || _currentInstruction.BranchTargets.Count == 0)
        {
            throw new InvalidOperationException("The current instruction has no branch target.");
        }

        ReadDecodedOperand();
        return _currentInstruction.BranchTargets[0].OperationIndex;
    }

    internal void JumpToOperationIndex(int operationIndex)
    {
        if (_executionPlan is null)
        {
            throw new InvalidOperationException("An execution plan is not active.");
        }

        if ((uint)operationIndex > (uint)_executionPlan.Operations.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(operationIndex));
        }

        IP = operationIndex == _executionPlan.Operations.Count
            ? _executionPlan.CodeLength
            : _executionPlan.Operations[operationIndex].ByteOffset;
        _currentOperation = null;
        _currentInstruction = null;
    }

    private object ReadDecodedOperand()
    {
        if (_currentInstruction is null
            || (uint)_nextOperandIndex >= (uint)_currentInstruction.Operands.Count)
        {
            throw new InvalidOperationException("Decoded instruction operand underflow.");
        }

        return _currentInstruction.Operands[_nextOperandIndex++].RawValue;
    }

    private void SetInstructionPointer(long address)
    {
        if (_executionPlan is null)
        {
            IP = address;
            return;
        }

        var operationIndex = _executionPlan.GetOperationIndex(checked((int)address));
        JumpToOperationIndex(operationIndex);
    }
}