namespace EVIL.Assessment.Tests.SVM.Runtime;

using System.Text;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;

public class DynamicValueEqualityTests
{
    [Test]
    public void Equals_WithNativeObjects_UsesSameEqualityAsIsValueEqualTo()
    {
        var left = DynamicValue.FromObject(new StringBuilder("same"));
        var right = DynamicValue.FromObject(new StringBuilder("same"));

        Assert.That(left.IsValueEqualTo(right), Is.False);
        Assert.That(left.Equals(right), Is.False);
        Assert.That(left == right, Is.False);
    }

}