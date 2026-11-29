namespace EVIL.SVM.Runtime.Extensions;

using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;

public static partial class FunctionArguments
{
    public static Table ToTable(this DynamicValue[] args)
    {
        var ret = new Table();

        for (var i = 0; i < args.Length; i++)
            ret[i] = args[i];
            
        return ret;
    }

    public static Array ToArray(this DynamicValue[] args)
    {
        var ret = new Array(args.Length);

        for (var i = 0; i < args.Length; i++)
            ret[i] = args[i];

        return ret;
    }
}