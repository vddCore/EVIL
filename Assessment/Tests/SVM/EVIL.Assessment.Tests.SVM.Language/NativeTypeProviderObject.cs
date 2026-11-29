namespace EVIL.Assessment.Tests.SVM.Language;

using EVIL.SVM.ExecutionEngine.Marshaling;

public class NativeTypeProviderObject : INativeTypeProvider
{
    public string ProvideType()
        => "SomeNativeTypeLol";
}