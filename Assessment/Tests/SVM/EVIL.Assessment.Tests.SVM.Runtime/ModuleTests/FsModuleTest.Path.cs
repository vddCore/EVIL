namespace EVIL.Assessment.Tests.SVM.Runtime.ModuleTests;

using System.IO;
using EVIL.SVM.Runtime.Modules;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;
using Shouldly;

public class FsModulePathTests : ModuleTest<FsModule>
{
    [Test]
    public void GetPathSeparator_OnCurrentPlatform_ReturnsPathSeparator()
    {
        var result = EvilTestResult(
            "fn test() -> fs.path.sep;"
        );

        result.Type.ShouldBe(DynamicValueType.String);
        result.ShouldBe(Path.PathSeparator.ToString());
    }

    [Test]
    public void GetAltPathSeparator_OnCurrentPlatform_ReturnsAlternateSeparator()
    {
        var result = EvilTestResult(
            "fn test() -> fs.path.alt_sep;"
        );

        result.Type.ShouldBe(DynamicValueType.String);
        result.ShouldBe(Path.AltDirectorySeparatorChar.ToString());
    }

    [Test]
    public void GetBadPathChars_OnCurrentPlatform_ReturnsInvalidCharacters()
    {
        var result = EvilTestResult(
            "fn test() -> fs.path.bad_path_chars;"
        );

        result.Type.ShouldBe(DynamicValueType.Array);
            
        var chars = Path.GetInvalidPathChars();
        var array = result.Array!;
        for (var i = 0; i < array.Length; i++)
        {
            array[i].Type.ShouldBe(DynamicValueType.String);
            array[i].String.ShouldBe(chars[i].ToString());
        }
    }
        
    [Test]
    public void GetBadNameChars_OnCurrentPlatform_ReturnsInvalidNameCharacters()
    {
        var result = EvilTestResult(
            "fn test() -> fs.path.bad_fname_chars;"
        );

        result.Type.ShouldBe(DynamicValueType.Array);
            
        var chars = Path.GetInvalidFileNameChars();
        var array = result.Array!;
        for (var i = 0; i < array.Length; i++)
        {
            array[i].Type.ShouldBe(DynamicValueType.String);
            array[i].String.ShouldBe(chars[i].ToString());
        }
    }
        
    [Test]
    public void GetTempDirPath_OnCurrentPlatform_ReturnsTemporaryDirectory()
    {
        var tempDir = Path.GetTempPath();
        var result = EvilTestResult(
            "fn test() -> fs.path.temp_dir;"
        );
            
        result.Type.ShouldBe(DynamicValueType.String);
        result.ShouldBe(tempDir);
    }
        
    [Test]
    public void GetRandomFileName_WhenCalled_ReturnsRandomName()
    {
        var result = EvilTestResult(
            "fn test() -> fs.path.rand_fname;"
        );
            
        result.Type.ShouldBe(DynamicValueType.String);
        string.IsNullOrEmpty(result.String!).ShouldBe(false);
    }
        
    [Test]
    public void Combine_WithPathSegments_JoinsSegments()
    {
        var result = EvilTestResult(
            "fn test() -> fs.path.cmb('c:', 'weird stuff', 'test');"
        );

        result.Type.ShouldBe(DynamicValueType.String);
        result.ShouldBe("c:/weird stuff/test");
    }

    [Test]
    public void GetFileName_WithExtension_ReturnsFileName()
    {
        var result = EvilTestResult(
            "fn test() -> fs.path.get_fname('/var/lib/something.so.1');"
        );
            
        result.Type.ShouldBe(DynamicValueType.String);
        result.ShouldBe("something.so.1");
    }
        
    [Test]
    public void GetFileName_WithoutExtension_ReturnsFileName()
    {
        var result = EvilTestResult(
            $"fn test() -> fs.path.get_fname(" +
            $"  '/var/lib/something.so.1'," +
            $"  true" +
            $");"
        );
            
        result.Type.ShouldBe(DynamicValueType.String);
        result.ShouldBe("something.so");
    }
        
    [Test]
    public void GetDirectoryName_WithFilePath_ReturnsDirectoryName()
    {
        var result = EvilTestResult(
            $"fn test() -> fs.path.get_dname(" +
            $"  'c:/program files (x86)/btw/buy/deadlink.exe'" +
            $");"
        );
            
        result.Type.ShouldBe(DynamicValueType.String);
        result.ShouldBe("c:/program files (x86)/btw/buy");
    }

    [Test]
    public void Exists_WithExistingPath_ReturnsTrue()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            Path.GetTempFileName()
        ).Replace('\\', '/');
            
        File.Create(path).Dispose();

        var resultFile = EvilTestResult(
            $"fn test() -> fs.path.exists('{path}');"
        );
        resultFile.Type.ShouldBe(DynamicValueType.Boolean);
        resultFile.ShouldBe(true);
        File.Delete(path);

        Directory.CreateDirectory(path);

        var resultDirectory = EvilTestResult(
            $"fn test() -> fs.path.exists('{path}');"
        );
        resultDirectory.Type.ShouldBe(DynamicValueType.Boolean);
        resultDirectory.ShouldBe(true);
        Directory.Delete(path, true);
    }

    [Test]
    public void GetExtension_WithFilePath_ReturnsExtension()
    {
        var result = EvilTestResult(
            "fn test() -> fs.path.get_ext('dobry_jezu.exe');"
        );

        result.Type.ShouldBe(DynamicValueType.String);
        result.ShouldBe(".exe");
    }
        
    [Test]
    public void HasExtension_WithExtendedPath_ReturnsTrue()
    {
        var result = EvilTestResult(
            "fn test() -> fs.path.has_ext('dobry_jezu.exe');"
        );

        result.Type.ShouldBe(DynamicValueType.Boolean);
        result.ShouldBe(true);
            
        result = EvilTestResult(
            "fn test() -> fs.path.has_ext('dobry_jezu');"
        );
            
        result.Type.ShouldBe(DynamicValueType.Boolean);
        result.ShouldBe(false);
    }

    [Test]
    public void ChangeExtension_WithNewExtension_ReplacesExistingExtension()
    {
        var result = EvilTestResult(
            $"fn test() -> fs.path.chg_ext(" +
            $"  '/root/dobry_jezu.exe'," +
            $"  '.png'" +
            $");"
        );

        result.Type.ShouldBe(DynamicValueType.String);
        result.ShouldBe("/root/dobry_jezu.png");
    }
        
    [Test]
    public void RemoveExtension_WithExtendedPath_ReturnsExtensionlessPath()
    {
        var result = EvilTestResult(
            $"fn test() -> fs.path.chg_ext(" +
            $"  '/root/dobry_jezu.exe'," +
            $"  nil" +
            $");"
        );

        result.Type.ShouldBe(DynamicValueType.String);
        result.ShouldBe("/root/dobry_jezu");
    }
}