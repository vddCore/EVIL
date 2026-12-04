namespace EVIL.Assessment.Tests.SVM.LSP;

using System;
using System.IO;
using EVIL.SVM.LanguageServer;
using Shouldly;

[TestFixture]
public class LspGlobalsConfigurationTests
{
    [Test]
    public void Load_WithValidConfiguration_ReturnsNamesInOrder()
    {
        var path = WriteConfiguration("[\"CUSTOM\", \"math\"]");

        try
        {
            LspGlobalsConfiguration.Load(path).ShouldBe(["CUSTOM", "math"]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void Load_WhenConfigurationIsMissing_ReportsPath()
    {
        var path = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}", "globals.json");

        var exception = Should.Throw<InvalidOperationException>(() => LspGlobalsConfiguration.Load(path));

        exception.Message.ShouldContain(path);
    }

    [TestCase("{")]
    [TestCase("{}")]
    [TestCase("null")]
    [TestCase("[null]")]
    [TestCase("[\"   \"]")]
    [TestCase("[\"CUSTOM\", \"CUSTOM\"]")]
    [TestCase("[\"not valid\"]")]
    [TestCase("[\"9invalid\"]")]
    [TestCase("[1]")]
    public void Load_WithMalformedOrInvalidConfiguration_ReportsPath(string json)
    {
        var path = WriteConfiguration(json);

        try
        {
            var exception = Should.Throw<InvalidOperationException>(() => LspGlobalsConfiguration.Load(path));

            exception.Message.ShouldContain(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string WriteConfiguration(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), $"evil-lsp-globals-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        return path;
    }
}