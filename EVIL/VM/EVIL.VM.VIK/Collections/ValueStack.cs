namespace EVIL.VM.VIK.Collections;

using System;
using System.Runtime.CompilerServices;
using EVIL.VM.VIK.TypeSystem;
using _Array = System.Array;

public sealed class ValueStack(int initialCapacity = 1024)
{
    private DynamicValue[] _items = new DynamicValue[initialCapacity];
    private string?[]? _origins;

    internal int Capacity => _items.Length;
    internal DynamicValue[] Items => _items;
    
    public int Count { get; private set; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Push(DynamicValue value, string? origin = null)
    {
        if (Count == _items.Length)
        {
            _Array.Resize(ref _items, _items.Length * 2);
            
            if (_origins != null)
            {
                _Array.Resize(ref _origins, _items.Length);
            }
        }

        if (origin != null && _origins == null)
        {
            _origins = new string?[_items.Length];
        }

        if (_origins != null)
        {
            _origins[Count] = origin;
        }

        _items[Count++] = value;
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DynamicValue Pop()
        => Pop(out _);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DynamicValue Pop(out string? origin)
    {
        if (Count == 0)
        {
            throw new InvalidOperationException("Stack is empty");
        }

        var index = --Count;
        var value = _items[index];
        origin = _origins?[index];
        _items[index] = DynamicValue.Nil;
        
        if (_origins != null)
        {
            _origins[index] = null;
        }

        return value;
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryPop(out DynamicValue value)
        => TryPop(out value, out _);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryPop(out DynamicValue value, out string? origin)
    {
        value = DynamicValue.Nil;
        origin = null;

        if (Count == 0)
        {
            return false;
        }

        var index = --Count;
        value = _items[index];
        origin = _origins?[index];
        
        _items[index] = DynamicValue.Nil;

        if (_origins != null)
        {
            _origins[index] = null;
        }

        return true;
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DynamicValue Peek()
        => Peek(out _);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DynamicValue Peek(out string? origin)
    {
        if (Count == 0)
        {
            throw new InvalidOperationException("Stack is empty");
        }

        var index = Count - 1;
        origin = _origins?[index];
        return _items[index];
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryPeek(out DynamicValue value)
    {
        value = DynamicValue.Nil;
        
        if (Count == 0)
        {
            return false;
        }
            
        value = _items[Count - 1];
        return true;
    }
    
    public void Clear()
    {
        _Array.Clear(_items, 0, Count);
        
        if (_origins != null)
        {
            _Array.Clear(_origins, 0, Count);
        }

        Count = 0;
    }

    public void TrimExcess()
    {
        var targetCapacity = Math.Max(initialCapacity, Count);
        
        if (targetCapacity < _items.Length)
        {
            _Array.Resize(ref _items, targetCapacity);
            
            if (_origins != null)
            {
                _Array.Resize(ref _origins, targetCapacity);
            }
        }
    }

    public void RestoreTo(int count)
    {
        if (count < 0 || count > Count)
        {
            throw new InvalidOperationException(
                "Invalid evaluation stack checkpoint."
            );
        }

        _Array.Clear(
            _items,
            count,
            Count - count
        );

        if (_origins != null)
        {
            _Array.Clear(_origins, count, Count - count);
        }

        Count = count;
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DynamicValue[] PopArguments(int count)
    {
        if (count == 0)
        {
            return [];
        }

        if (Count < count)
        {
            throw new InvalidOperationException("Stack underflow");
        }

        var args = new DynamicValue[count];

        Count -= count;
        _Array.Copy(
            _items,
            Count,
            args,
            0,
            count
        );
        _Array.Clear(_items, Count, count);

        if (_origins != null)
        {
            _Array.Clear(_origins, Count, count);
        }

        return args;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PopTo(Span<DynamicValue> destination)
    {
        var count = destination.Length;
        
        if (count == 0)
        {
            return;
        }

        if (Count < count)
        {
            throw new InvalidOperationException("Stack underflow");
        }

        var start = Count - count;
        Count = start;

        if (_origins != null)
        {
            _Array.Clear(_origins, Count, count);
        }

        try
        {
            if (count == 1)
            {
                destination[0] = _items[Count];
                return;
            }

            if (count == 2)
            {
                destination[0] = _items[Count];
                destination[1] = _items[Count + 1];
                return;
            }

            if (count == 3)
            {
                destination[0] = _items[Count];
                destination[1] = _items[Count + 1];
                destination[2] = _items[Count + 2];
                return;
            }

            if (count == 4)
            {
                destination[0] = _items[Count];
                destination[1] = _items[Count + 1];
                destination[2] = _items[Count + 2];
                destination[3] = _items[Count + 3];
                return;
            }

            new ReadOnlySpan<DynamicValue>(
                _items,
                Count,
                count
            ).CopyTo(destination);
        }
        finally
        {
            _Array.Clear(_items, start, count);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<DynamicValue> PopSpan(int count)
    {
        if (count == 0)
        {
            return [];
        }

        if (Count < count)
        {
            throw new InvalidOperationException("Stack underflow");
        }

        Count -= count;
        
        if (_origins != null)
        {
            _Array.Clear(_origins, Count, count);
        }

        return new ReadOnlySpan<DynamicValue>(_items, Count, count);
    }

    public PoppedSpan PopSpanForConsumption(int count)
    {
        if (count < 0 || count > Count)
        {
            throw new InvalidOperationException("Stack underflow");
        }

        var start = Count - count;
        Count = start;

        if (_origins != null)
        {
            _Array.Clear(_origins, start, count);
        }

        return new PoppedSpan(this, start, count);
    }

    internal void ClearPoppedSpan(int start, int count)
        => _Array.Clear(_items, start, count);
}
