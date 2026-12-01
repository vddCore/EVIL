namespace EVIL.SVM.Debugger;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using EVIL.SVM.ExecutionEngine.Diagnostics.Debugging;

internal sealed class DebugLocationComparer : IEqualityComparer<(DebugDatabase Database, int IP)>
{
    public bool Equals((DebugDatabase Database, int IP) x, (DebugDatabase Database, int IP) y)
        => ReferenceEquals(x.Database, y.Database) && x.IP == y.IP;

    public int GetHashCode((DebugDatabase Database, int IP) obj)
        => HashCode.Combine(RuntimeHelpers.GetHashCode(obj.Database), obj.IP);
}