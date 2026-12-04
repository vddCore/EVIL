namespace EVIL.Assessment.Tests.SVM.Runtime.ModuleTests;

using EVIL.SVM.Runtime.Modules;
using EVIL.VM.VIK.Collections;
using NUnit.Framework;
using Shouldly;

public class StringModuleTest : ModuleTest<StringModule>
{
    [Test]
    public void ToChar_WithCharacterCode_ReturnsCharacter()
    {
        EvilTestResult(
            "fn test() -> str.chr(0x65);"
        ).ShouldBe("e");
    }
        
    [Test]
    public void Explode_WithString_ReturnsCharacters()
    {
        var array = (Array)EvilTestResult(
            "fn test() -> str.explode('abcdef');"
        );

        array[0].ShouldBe("a");
        array[1].ShouldBe("b");
        array[2].ShouldBe("c");
        array[3].ShouldBe("d");
        array[4].ShouldBe("e");
        array[5].ShouldBe("f");
    }
        
    [Test]
    public void Split_WithDelimiter_ReturnsSegments()
    {
        var array = (Array)EvilTestResult(
            "fn test() -> str.spl('abc|def|ghi', '|');"
        );

        array[0].ShouldBe("abc");
        array[1].ShouldBe("def");
        array[2].ShouldBe("ghi");
    }

    [Test]
    public void Join_WithNoValues_ReturnsEmptyString()
    {
        EvilTestResult(
            "fn test() -> str.join(str.empty);"
        ).ShouldBe(string.Empty);
    }

    [Test]
    public void Join_WithMixedValues_FormatsAndSeparatesThem()
    {
        EvilTestResult(
            "fn test() -> str.join('|', 1, 'test', true);"
        ).ShouldBe("1|test|true");
    }

    [Test]
    public void Repeat_WithPositiveCount_RepeatsString()
    {
        EvilTestResult(
            "fn test() -> str.repeat('test', 4);"
        ).ShouldBe("testtesttesttest");
    }

    [Test]
    public void IndexOf_WithCharacter_ReturnsFirstPosition()
    {
        EvilTestResult(
            "fn test() -> str.index_of('hello, world!', 'w');"
        ).ShouldBe(7);
    }

    [Test]
    public void LastIndexOf_WithRepeatedSubstring_ReturnsLastPosition()
    {
        EvilTestResult(
            "fn test() -> str.last_index_of('hello hello hello hello', 'hello');"
        ).ShouldBe(18);
    }

    [Test]
    public void IsWhiteSpace_WithEmptyString_ReturnsTrue()
    {
        EvilTestResult(
            "fn test() -> str.is_whitespace('');"
        ).ShouldBe(true);
    }

    [Test]
    public void LeftPad_WithTargetLength_PadsOnLeft()
    {
        EvilTestResult(
            "fn test() -> str.lpad('2137', '0', 8);"
        ).ShouldBe("00002137");
    }

    [Test]
    public void RightPad_WithTargetLength_PadsOnRight()
    {
        EvilTestResult(
            "fn test() -> str.rpad('2137', '0', 8);"
        ).ShouldBe("21370000");
    }

    [Test]
    public void LeftTrim_WithTrimCharacters_RemovesPrefixCharacters()
    {
        EvilTestResult(
            "fn test() -> str.ltrim('21372', '2');"
        ).ShouldBe("1372");
    }

    [Test]
    public void RightTrim_WithMultipleTrimCharacters_RemovesSuffixCharacters()
    {
        EvilTestResult(
            "fn test() -> str.rtrim('21372', '2', '7');"
        ).ShouldBe("213");
    }

    [Test]
    public void Trim_WithTrimCharacters_RemovesBothEnds()
    {
        EvilTestResult(
            "fn test() -> str.trim('21372', '2');"
        ).ShouldBe("137");
    }

    [Test]
    public void UpperCase_WithUnicodeText_ReturnsUppercaseString()
    {
        EvilTestResult(
            "fn test() -> str.ucase('i was lowercase. ą.');"
        ).ShouldBe("I WAS LOWERCASE. Ą.");
    }

    [Test]
    public void LowerCase_WithUnicodeText_ReturnsLowercaseString()
    {
        EvilTestResult(
            "fn test() -> str.lcase('I WAS UPPERCASE ONCE. Ą.');"
        ).ShouldBe("i was uppercase once. ą.");
    }

    [Test]
    public void SubstringFrom_WithStartIndex_ReturnsRemainingText()
    {
        EvilTestResult(
            "fn test() -> str.sub('hello, world', 7);"
        ).ShouldBe("world");
    }

    [Test]
    public void SubstringFrom_WithNilEndIndex_ReturnsRemainingText()
    {
        EvilTestResult(
            "fn test() -> str.sub('hello, world', 7, nil, true);"
        ).ShouldBe("world");
    }

    [Test]
    public void SubstringFromTo_WithStartAndEndIndexes_ReturnsRange()
    {
        EvilTestResult(
            "fn test() -> str.sub('hello, world', 3, 7, true);"
        ).ShouldBe("lo, w");
    }
        
    [Test]
    public void SubstringFromTo_WithZeroIndexes_ReturnsFirstCharacter()
    {
        EvilTestResult(
            "fn test() -> str.sub('hello, world', 0, 0, true);"
        ).ShouldBe("h");
    }
        
    [Test]
    public void SubstringFromTo_WithOneCharacterRange_ReturnsFirstTwoCharacters()
    {
        EvilTestResult(
            "fn test() -> str.sub('hello, world', 0, 1, true);"
        ).ShouldBe("he");
    }
        
    [Test]
    public void SubstringFromTo_WithEndBeyondLength_ReturnsAvailableSuffix()
    {
        EvilTestResult(
            "fn test() -> str.sub('hello, world', 4, 15, true);"
        ).ShouldBe("o, world");
    }

    [Test]
    public void StartsWith_WithMatchingPrefix_ReturnsTrue()
    {
        EvilTestResult(
            "fn test() -> str.starts_with('hello, world', 'hel');"
        ).ShouldBe(true);
    }

    [Test]
    public void EndsWith_WithMatchingSuffix_ReturnsTrue()
    {
        EvilTestResult(
            "fn test() -> str.ends_with('hello, world', 'orld');"
        ).ShouldBe(true);
    }

    [Test]
    public void RegexMatch_WithRepeatedWordNumberPattern_ReturnsEachMatch()
    {
        var array = (Array)EvilTestResult(
            "fn test() -> str.rmatch(" +
            "   'This 21 is 37 an example 00 of 12 a test string 99.'," +
            @"   '(\\w+) (\\d+)'" +
            ");"
        );

        array.Length.ShouldBe(5);
        array[0].Table!["value"].ShouldBe("This 21");
        array[1].Table!["value"].ShouldBe("is 37");
        array[2].Table!["value"].ShouldBe("example 00");
        array[3].Table!["value"].ShouldBe("of 12");
        array[4].Table!["value"].ShouldBe("string 99");
    }
}