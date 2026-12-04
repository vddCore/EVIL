namespace EVIL.Assessment.Tests.SVM.Runtime.ModuleTests;

using System;
using System.IO;
using EVIL.SVM.Runtime.Modules;
using NUnit.Framework;
using Shouldly;

public class IoModuleTest : ModuleTest<IoModule>
{
    [Test]
    public void Print_WithMessage_WritesToStandardOutput()
    {
        var src = "fn test() -> io.print(\"hello, world\");";
        var originalOut = Console.Out;

        using (var ms = new MemoryStream())
        {
            using (var sw = new StreamWriter(ms))
            {
                sw.AutoFlush = true;
                Console.SetOut(sw);
                    
                EvilTestResult(src).ShouldBe(12);
                ms.Seek(0, SeekOrigin.Begin);

                using (var sr = new StreamReader(ms, leaveOpen: true))
                {
                    sr.ReadToEnd().ShouldBe("hello, world");
                }
            }
        }

        Console.SetOut(originalOut);
    }

    [Test]
    public void PrintLine_WithMessage_WritesLineToStandardOutput()
    {
        var src = "fn test() -> io.println(\"hello, world\");";
        var originalOut = Console.Out;

        using (var ms = new MemoryStream())
        {
            using (var sw = new StreamWriter(ms))
            {
                sw.AutoFlush = true;
                Console.SetOut(sw);
                    
                EvilTestResult(src).ShouldBe("hello, world".Length + Environment.NewLine.Length);
                ms.Seek(0, SeekOrigin.Begin);

                using (var sr = new StreamReader(ms, leaveOpen: true))
                {
                    sr.ReadToEnd().ShouldBe($"hello, world{Environment.NewLine}");
                }
            }
        }

        Console.SetOut(originalOut);
    }
}