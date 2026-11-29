namespace EVIL.VM.VIK.Collections;

using System.Collections.Generic;
using EVIL.VM.VIK.TypeSystem;

public interface IDynamicValueCollection : IEnumerable<KeyValuePair<DynamicValue, DynamicValue>>
{
    DynamicValue this[DynamicValue index] { get; set; }
}