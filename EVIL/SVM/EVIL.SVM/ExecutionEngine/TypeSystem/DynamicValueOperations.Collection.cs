namespace EVIL.SVM.ExecutionEngine.TypeSystem;

using EVIL.SVM.ExecutionEngine.Diagnostics.TypeExtensions;
using EVIL.VM.VIK;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.TypeSystem;

public partial class DynamicValueOperations
{
    public static DynamicValue SetEntry(
        this DynamicValue a,
        DynamicValue key,
        DynamicValue value,
        string? aOrigin = null,
        string? keyOrigin = null,
        string? valueOrigin = null)
    {
        if (a.Type == DynamicValueType.Table)
        {
            a.Table!.Set(key, value);
        }
        else if (a.Type == DynamicValueType.Array)
        {
            try
            {
                a.Array![key] = value;
            }
            catch (ArrayException exception) when (aOrigin != null || keyOrigin != null)
            {
                throw new ArrayException(
                    $"{exception.Message} (target {Describe(a, aOrigin)}, index {Describe(key, keyOrigin)}).",
                    exception
                );
            }
        }
        else if (a.Type == DynamicValueType.Error)
        {
            a.GetExtensionValue<Error>()![key] = value;
        }
        else if (a.Type == DynamicValueType.NativeObject 
                 && a.NativeObject is IWriteableObject writeable)
        {
            writeable.Set(key, value);
        }
        else
        {
            throw new UnsupportedDynamicValueOperationException(
                $"Attempt to set an entry of a {Describe(a, aOrigin)} which is not an Array, a Table, nor a writeable object."
            );
        }

        return value;
    }
}