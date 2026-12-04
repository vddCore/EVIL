namespace EVIL.Assessment.Tests.SVM.Runtime.ModuleTests;

using EVIL.SVM.Runtime.Modules;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;
using Shouldly;
using static EVIL.VM.VIK.TypeSystem.DynamicValue;

public class ArrayModuleTest : ModuleTest<ArrayModule>
{
    [Test]
    public void IndexOf_WithMixedValues_ReturnsZeroBasedIndexes()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array() { 1, 2, 3, 'a string', false };" +
            "  ret array() {" +
            "    arr.index_of(values, 'a string')," +
            "    arr.index_of(values, 3)," +
            "    arr.index_of(values, false)" +
            "  };" +
            "}"
        );

        result.Type.ShouldBe(DynamicValueType.Array);

        var arr = result.Array!;
        arr[0].ShouldBe(3);
        arr[1].ShouldBe(2);
        arr[2].ShouldBe(4);
    }

    [Test]
    public void Fill_WithAllocatedArray_FillsAllElements()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array(5);" +
            "  arr.fill(values, 'a string');" +
            "  ret values;" +
            "}"
        );

        result.Type.ShouldBe(DynamicValueType.Array);

        var arr = result.Array!;
        arr[0].ShouldBe("a string");
        arr[1].ShouldBe("a string");
        arr[2].ShouldBe("a string");
        arr[3].ShouldBe("a string");
        arr[4].ShouldBe("a string");
    }

    [Test]
    public void Resize_WhenExpandingArray_FillsNewElementsWithNil()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array() { 21.37 };" +
            "  ret {" +
            "    arr: values, /* remember tables and arrays are passed by ref */" +
            "    pre_resize_sz: #values," +
            "    resize_ret: arr.resize(values, 5)," +
            "    post_resize_sz: #values" +
            "  };" +
            "}"
        );

        result.Type.ShouldBe(DynamicValueType.Table);
        var table = result.Table!;

        table["pre_resize_sz"].ShouldBe(1);
        table["resize_ret"].ShouldBe(5);
        table["post_resize_sz"].ShouldBe(5);
            
        table["arr"].Type.ShouldBe(DynamicValueType.Array);
        var array = table["arr"].Array!;

        array[0].ShouldBe(21.37);
        array[1].ShouldBe(Nil);
        array[2].ShouldBe(Nil);
        array[3].ShouldBe(Nil);
        array[4].ShouldBe(Nil);
    }

    [Test]
    public void Push_WithMultipleValues_AppendsInOrder()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array() { 2, 1, 3, 7 };" +
            "  arr.push(values, 0, 0, 0, 0);" +
            "" +
            "  ret values;" +
            "}"
        );

        result.Type.ShouldBe(DynamicValueType.Array);
        var arr = result.Array!;

        arr.Length.ShouldBe(8);
            
        arr[0].ShouldBe(2);
        arr[1].ShouldBe(1);
        arr[2].ShouldBe(3);
        arr[3].ShouldBe(7);
        arr[4].ShouldBe(0);
        arr[5].ShouldBe(0);
        arr[6].ShouldBe(0);
        arr[7].ShouldBe(0);
    }

    [Test]
    public void Insert_WithFrontIndex_InsertsValuesAtFront()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array() { 2, 1, 3, 7 };" +
            "  arr.insert(values, 0, 0, 0, 0, 0);" +
            "" +
            "  ret values;" +
            "}"
        );

        result.Type.ShouldBe(DynamicValueType.Array);
        var arr = result.Array!;

        arr.Length.ShouldBe(8);
            
        arr[0].ShouldBe(0);
        arr[1].ShouldBe(0);
        arr[2].ShouldBe(0);
        arr[3].ShouldBe(0);
        arr[4].ShouldBe(2);
        arr[5].ShouldBe(1);
        arr[6].ShouldBe(3);
        arr[7].ShouldBe(7);
    }
        
    [Test]
    public void Insert_WithMiddleIndex_InsertsValuesAtIndex()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array() { 2, 1, 3, 7 };" +
            "  arr.insert(values, 2, 0, 0, 0, 0);" +
            "" +
            "  ret values;" +
            "}"
        );

        result.Type.ShouldBe(DynamicValueType.Array);
        var arr = result.Array!;

        arr.Length.ShouldBe(8);
            
        arr[0].ShouldBe(2);
        arr[1].ShouldBe(1);
        arr[2].ShouldBe(0);
        arr[3].ShouldBe(0);
        arr[4].ShouldBe(0);
        arr[5].ShouldBe(0);
        arr[6].ShouldBe(3);
        arr[7].ShouldBe(7);
    }
        
    [Test]
    public void Insert_WithArrayLengthIndex_AppendsValues()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array() { 2, 1, 3, 7 };" +
            "  arr.insert(values, #values, 0, 0, 0, 0);" +
            "" +
            "  ret values;" +
            "}"
        );

        result.Type.ShouldBe(DynamicValueType.Array);
        var arr = result.Array!;

        arr.Length.ShouldBe(8);
            
        arr[0].ShouldBe(2);
        arr[1].ShouldBe(1);
        arr[2].ShouldBe(3);
        arr[3].ShouldBe(7);
        arr[4].ShouldBe(0);
        arr[5].ShouldBe(0);
        arr[6].ShouldBe(0);
        arr[7].ShouldBe(0);
    }
    
    [Test]
    public void Delete_AtFrontIndex_RemovesFirstElement()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array() { 4, 2, 1, 3, 7 };" +
            "  arr.delete(values, 0);" +
            "" +
            "  ret values;" +
            "}"
        );

        result.Type.ShouldBe(DynamicValueType.Array);
        var arr = result.Array!;

        arr.Length.ShouldBe(4);
            
        arr[0].ShouldBe(2);
        arr[1].ShouldBe(1);
        arr[2].ShouldBe(3);
        arr[3].ShouldBe(7);
    }
    
    [Test]
    public void Delete_AtMiddleIndex_RemovesSelectedElement()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array() { 2, 1, 4, 3, 7 };" +
            "  arr.delete(values, 2);" +
            "" +
            "  ret values;" +
            "}"
        );

        result.Type.ShouldBe(DynamicValueType.Array);
        var arr = result.Array!;

        arr.Length.ShouldBe(4);
            
        arr[0].ShouldBe(2);
        arr[1].ShouldBe(1);
        arr[2].ShouldBe(3);
        arr[3].ShouldBe(7);
    }
    
    [Test]
    public void Delete_AtLastIndex_RemovesLastElement()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array() { 2, 1, 3, 7, 4 };" +
            "  arr.delete(values, #values - 1);" +
            "" +
            "  ret values;" +
            "}"
        );

        result.Type.ShouldBe(DynamicValueType.Array);
        var arr = result.Array!;

        arr.Length.ShouldBe(4);
            
        arr[0].ShouldBe(2);
        arr[1].ShouldBe(1);
        arr[2].ShouldBe(3);
        arr[3].ShouldBe(7);
    }

    [Test]
    public void RightShift_Repeatedly_RemovesLastValues()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array() { 2, 1, 3, 7 };" +
            "" +
            "  ret {" +
            "    shifted: array() {" +
            "      arr.rsh(values)," +
            "      arr.rsh(values)" +
            "    }," +
            "    values: values" +
            "  };" +
            "}"
        );
            
        result.Type.ShouldBe(DynamicValueType.Table);
            
        var tbl = result.Table!;
        tbl["shifted"].Type.ShouldBe(DynamicValueType.Array);
            
        var shiftedValues = tbl["shifted"].Array!;
        shiftedValues.Length.ShouldBe(2);
        shiftedValues[0].ShouldBe(7);
        shiftedValues[1].ShouldBe(3);

        tbl["values"].Type.ShouldBe(DynamicValueType.Array);
        var remainingValues = tbl["values"].Array!;
        remainingValues.Length.ShouldBe(2);
        remainingValues[0].ShouldBe(2);
        remainingValues[1].ShouldBe(1);
    }
        
    [Test]
    public void LeftShift_Repeatedly_RemovesFirstValues()
    {
        var result = EvilTestResult(
            "fn test() {" +
            "  val values = array() { 2, 1, 3, 7 };" +
            "" +
            "  ret {" +
            "    shifted: array() {" +
            "      arr.lsh(values)," +
            "      arr.lsh(values)" +
            "    }," +
            "    values: values" +
            "  };" +
            "}"
        );
            
        result.Type.ShouldBe(DynamicValueType.Table);
            
        var tbl = result.Table!;
        tbl["shifted"].Type.ShouldBe(DynamicValueType.Array);
            
        var shiftedValues = tbl["shifted"].Array!;
        shiftedValues.Length.ShouldBe(2);
        shiftedValues[0].ShouldBe(2);
        shiftedValues[1].ShouldBe(1);

        tbl["values"].Type.ShouldBe(DynamicValueType.Array);
        var remainingValues = tbl["values"].Array!;
        remainingValues.Length.ShouldBe(2);
        remainingValues[0].ShouldBe(3);
        remainingValues[1].ShouldBe(7);
    }
}