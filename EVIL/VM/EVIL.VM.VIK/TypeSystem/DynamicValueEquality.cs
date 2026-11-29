namespace EVIL.VM.VIK.TypeSystem;

public static class DynamicValueEquality
{
    public static bool AreEqual(DynamicValue left, DynamicValue right)
        => left.IsValueEqualTo(right);

    public static bool AreDeeplyEqual(DynamicValue left, DynamicValue right)
    {
        if (left.Type != right.Type)
        {
            return false;
        }

        return left.Type switch
        {
            DynamicValueType.Table => left.Table!.IsDeeplyEqualTo(right.Table!),
            DynamicValueType.Array => left.Array!.IsDeeplyEqualTo(right.Array!),
            _ => left.IsValueEqualTo(right)
        };
    }
}