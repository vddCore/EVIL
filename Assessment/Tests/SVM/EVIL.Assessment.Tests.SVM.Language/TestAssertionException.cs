namespace EVIL.Assessment.Tests.SVM.Language;

using System;

public class TestAssertionException : Exception
{
    public TestAssertionException(string message)
        : base(message)
    {
    }
}