namespace EVIL.VM.VIK.Collections;

using System;
using EVIL.VM.VIK.TypeSystem;

public readonly ref struct PoppedSpan
{
    private readonly ValueStack _owner;
    private readonly int _start;

    public ReadOnlySpan<DynamicValue> Values { get; }

    internal PoppedSpan(ValueStack owner, int start, int count)
    {
        _owner = owner;
        _start = start;
        
        Values = new ReadOnlySpan<DynamicValue>(
            owner.Items,
            start,
            count
        );
    }

    public void Dispose()
    {
        _owner.ClearPoppedSpan(
            _start,
            Values.Length
        );
    }
}