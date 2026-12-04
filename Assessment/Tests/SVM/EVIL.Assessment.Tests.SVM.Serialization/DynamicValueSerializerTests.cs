namespace EVIL.Assessment.Tests.SVM.Serialization;

using Array = EVIL.VM.VIK.Collections.Array;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EVIL.SVM.ExecutionEngine;
using EVIL.SVM.ExecutionEngine.Concurrency;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.ExecutionEngine.Serialization;
using EVIL.SVM.ExecutionEngine.TypeSystem;
using EVIL.SVM.TranslationEngine;
using EVIL.VM.VIK.Collections;
using EVIL.VM.VIK.Serialization;
using EVIL.VM.VIK.TypeSystem;
using NUnit.Framework;
using Shouldly;

public class DynamicValueSerializerTests
{
    [OneTimeSetUp]
    public void InitializeSerializer()
    {
        _ = new Compiler();
    }

    [Test]
    public void SerializeDeserialize_WithNilValue_PreservesValue()
    {
        var nilValue = DynamicValue.Nil;

        using (var ms = new MemoryStream())
        {
            nilValue.Serialize(ms);
            ms.Seek(0, SeekOrigin.Begin);

            DynamicValue.Deserialize(ms)
                .ShouldBeEquivalentTo(nilValue);
        }
    }

    [Test]
    public void SerializeDeserialize_WithNumberValue_PreservesValue()
    {
        var numberValue = new DynamicValue(2137);

        using (var ms = new MemoryStream())
        {
            numberValue.Serialize(ms);
            ms.Seek(0, SeekOrigin.Begin);

            DynamicValue.Deserialize(ms)
                .ShouldBeEquivalentTo(numberValue);
        }
    }

    [Test]
    public void SerializeDeserialize_WithStringValue_PreservesValue()
    {
        var stringValue = new DynamicValue("this is a test string 12342137");

        using (var ms = new MemoryStream())
        {
            stringValue.Serialize(ms);
            ms.Seek(0, SeekOrigin.Begin);

            DynamicValue.Deserialize(ms)
                .ShouldBeEquivalentTo(stringValue);
        }
    }

    [Test]
    public void SerializeDeserialize_WithBooleanValue_PreservesValue()
    {
        var booleanValue = new DynamicValue(true);

        using (var ms = new MemoryStream())
        {
            booleanValue.Serialize(ms);
            ms.Seek(0, SeekOrigin.Begin);

            DynamicValue.Deserialize(ms)
                .ShouldBeEquivalentTo(booleanValue);
        }
    }

    [Test]
    public void SerializeDeserialize_WithTableValue_PreservesNestedValues()
    {
        var tableValue = new DynamicValue(new Table()
        {
            ["key"] = "a string value",
            [2137] = "2137 + meow = uwu",
            [true] = false,
            ["a table"] = new Table()
            {
                ["inside a table"] = "inside a table",
                [2.137] = "666"
            }
        });

        using (var ms = new MemoryStream())
        {
            tableValue.Serialize(ms);
            ms.Seek(0, SeekOrigin.Begin);

            DynamicValue.Deserialize(ms)
                .IsDeeplyEqualTo(tableValue)
                .ShouldBe(true);
        }
    }

    [Test]
    public void SerializeDeserialize_WithArrayValue_PreservesNestedValues()
    {
        var arr = new Array(5);

        arr[0] = 1;
        arr[1] = new Table() { ["aaaa"] = 333, ["bbbb"] = "ąśćę" };
        arr[2] = "ąćżęłóń";
        arr[3] = -1234;
        arr[4] = true;

        var arrayValue = new DynamicValue(arr);

        using (var ms = new MemoryStream())
        {
            arrayValue.Serialize(ms);
            ms.Seek(0, SeekOrigin.Begin);

            DynamicValue.Deserialize(ms)
                .IsDeeplyEqualTo(arrayValue)
                .ShouldBe(true);
        }
    }

    [Test]
    public void SerializeDeserialize_WithChunkValue_ExecutesDeserializedChunk()
    {
        var compiler = new Compiler();
        var chunk = compiler.Compile("ret 1234;", "unit.test/TestFileName.vil");
        var chunkValue = new DynamicValue(chunk);

        using (var ms = new MemoryStream())
        {
            chunkValue.Serialize(ms);
            ms.Seek(0, SeekOrigin.Begin);

            var deserialized = DynamicValue.Deserialize(ms);

            var vm = new VirtualMachine();
            vm.Run();
            
            #pragma warning restore CS4014
            vm.MainFiber.Schedule(deserialized.GetExtensionValue<Chunk>()!);
            vm.MainFiber.BlockUntilFinished();
            var ret = vm.MainFiber.PopValue();
            vm.Stop();
            ret.ShouldBe(1234);
        }
    }

    [TestCase(-1)]
    [TestCase(67_108_865)]
    public void Deserialize_WithInvalidEmbeddedLength_RejectsChunkEnvelope(int length)
    {
        AssertMalformedEmbeddedChunk(CreateChunkEnvelope(length, []));
    }

    [Test]
    public void Deserialize_WithShortEmbeddedPayload_RejectsChunkEnvelope()
    {
        var chunk = new Compiler().Compile("ret 1234;");
        using var chunkStream = new MemoryStream();
        chunk.Serialize(chunkStream);
        var frame = chunkStream.ToArray();

        AssertMalformedEmbeddedChunk(CreateChunkEnvelope(frame.Length + 1, frame));
    }

    [Test]
    public void Deserialize_WithExtraEmbeddedPayloadBytes_RejectsChunkEnvelope()
    {
        var chunk = new Compiler().Compile("ret 1234;");
        using var chunkStream = new MemoryStream();
        chunk.Serialize(chunkStream);
        var frame = chunkStream.ToArray();
        var extendedFrame = new byte[frame.Length + 1];
        System.Array.Copy(frame, extendedFrame, frame.Length);
        extendedFrame[^1] = 0xA5;

        AssertMalformedEmbeddedChunk(CreateChunkEnvelope(extendedFrame.Length, extendedFrame));
    }

    [Test]
    public void SerializeDeserialize_WithTypeCodeValue_PreservesValue()
    {
        var typeCodeValue = new DynamicValue(DynamicValueType.Table);

        using (var ms = new MemoryStream())
        {
            typeCodeValue.Serialize(ms);
            ms.Seek(0, SeekOrigin.Begin);

            DynamicValue.Deserialize(ms)
                .ShouldBeEquivalentTo(typeCodeValue);
        }
    }

    [Test]
    public void SerializeDeserialize_WithNativeFunctionValue_PreservesInvocation()
    {
        var nativeFunctionValue = new DynamicValue(
            (NativeFunctionDelegate)TestNativeFunction
        );

        using (var ms = new MemoryStream())
        {
            nativeFunctionValue.Serialize(ms);
            ms.Seek(0, SeekOrigin.Begin);

            var deserialized = DynamicValue.Deserialize(ms);
            deserialized.ShouldBeEquivalentTo(
                new DynamicValue(
                    (NativeFunctionDelegate)TestNativeFunction
                )
            );

            var vm = new VirtualMachine();
            var compiler = new Compiler();
            var chunk = compiler.Compile(
                "ret testfunc();",
                "unit.test/TestFileName.vil"
            );

            vm.Run();
            vm.Global["testfunc"] = deserialized;
            vm.MainFiber.Schedule(chunk);
            vm.MainFiber.BlockUntilFinished();
            vm.Stop();
            var ret = vm.MainFiber.PopValue();
            ret.ShouldBe(2137);
        }
    }

    [Test]
    public void Serialize_WithCapturingNativeFunction_ThrowsSerializationException()
    {
        var nativeFunctionValue = new DynamicValue((NativeFunctionDelegate)((_, _) => 2137));

        Should.Throw<SerializationException>(() =>
        {
            using (var ms = new MemoryStream())
            {
                nativeFunctionValue.Serialize(ms);
            }
        });
    }

    [Test]
    public void SerializeDeserialize_WithNativeObjectValue_PreservesObjectTypeAndMessage()
    {
        var nativeObjectValue = new DynamicValue(new FormatException());

        using (var ms = new MemoryStream())
        {
            nativeObjectValue.Serialize(ms);
            ms.Seek(0, SeekOrigin.Begin);

            var deserialized = DynamicValue.Deserialize(ms);
            var deserializedException = deserialized.NativeObject.ShouldBeOfType<FormatException>();

            deserialized.Type.ShouldBe(DynamicValueType.NativeObject);
            deserializedException.Message.ShouldBe(((FormatException)nativeObjectValue.NativeObject!).Message);
        }
    }

    [Test]
    public void SerializeDeserialize_WithRegisteredExtensionCodec_PreservesValue()
    {
        const string extensionId = "AssessmentTestsIntegerV1";
        DynamicValueExtensionCodecRegistry.Register(new IntegerExtensionCodec(extensionId));

        var extension = new DynamicValueExtension<int>(
            DynamicValueType.Extension,
            42,
            EqualityComparer<int>.Default,
            value => value.ToString(),
            value => value.ToString(),
            extensionId
        );
        var value = DynamicValue.FromExtension(extension);
        var otherExtension = new DynamicValueExtension<int>(
            DynamicValueType.Extension,
            42,
            EqualityComparer<int>.Default,
            item => item.ToString(),
            item => item.ToString(),
            "AssessmentTestsOtherIntegerV1"
        );

        value.Equals(DynamicValue.FromExtension(otherExtension)).ShouldBe(false);

        using var stream = new MemoryStream();
        value.Serialize(stream);
        stream.Position = 0;

        var deserialized = DynamicValue.Deserialize(stream);
        deserialized.Type.ShouldBe(DynamicValueType.Extension);
        deserialized.Extension!.ExtensionId.ShouldBe(extensionId);
        deserialized.GetExtensionValue<int>().ShouldBe(42);
    }

    [Test]
    public void Serialize_WithUnregisteredExtensionCodec_ThrowsSerializationException()
    {
        var extension = new DynamicValueExtension<string>(
            DynamicValueType.Extension,
            "payload",
            EqualityComparer<string>.Default,
            value => value,
            value => value,
            "AssessmentTestsUnregisteredV1"
        );

        Should.Throw<SerializationException>(() =>
        {
            using var stream = new MemoryStream();
            DynamicValue.FromExtension(extension).Serialize(stream);
        });
    }

    [TestCase("")]
    [TestCase("1Invalid")]
    [TestCase("Invalid_Name")]
    [TestCase("Invalid.Name")]
    [TestCase("Náme")]
    public void CreateExtension_WithInvalidIdentifier_ThrowsArgumentException(string extensionId)
    {
        Should.Throw<ArgumentException>(() => new DynamicValueExtension<string>(
            DynamicValueType.Extension,
            "payload",
            EqualityComparer<string>.Default,
            value => value,
            value => value,
            extensionId
        ));
    }

    [TestCase("")]
    [TestCase("1Invalid")]
    [TestCase("Invalid_Name")]
    [TestCase("Invalid.Name")]
    [TestCase("Náme")]
    public void CreateDynamicValue_WithInvalidCustomExtensionIdentifier_ThrowsArgumentException(string extensionId)
    {
        var extension = new CustomExtension(extensionId);

        Should.Throw<ArgumentException>(() => new DynamicValue(extension));
        Should.Throw<ArgumentException>(() => new DynamicValue((object)extension));
    }

    [Test]
    public void CreateDynamicValue_WithValidCustomExtensionIdentifier_PreservesIdentifier()
    {
        var extension = new CustomExtension("ValidExtension42");

        new DynamicValue(extension).Extension!.ExtensionId.ShouldBe("ValidExtension42");
        new DynamicValue((object)extension).Extension!.ExtensionId.ShouldBe("ValidExtension42");
    }

    [TestCase("")]
    [TestCase("1Invalid")]
    [TestCase("Invalid_Name")]
    [TestCase("Invalid.Name")]
    [TestCase("Náme")]
    public void RegisterCodec_WithInvalidIdentifier_ThrowsArgumentException(string extensionId)
    {
        Should.Throw<ArgumentException>(
            () => DynamicValueExtensionCodecRegistry.Register(new IntegerExtensionCodec(extensionId))
        );
    }

    private sealed class IntegerExtensionCodec(string extensionId) : IDynamicValueExtensionCodec
    {
        public string ExtensionId { get; } = extensionId;

        public void Serialize(IDynamicValueExtension extension, Stream stream)
        {
            using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
            writer.Write((int)extension.Value);
        }

        public IDynamicValueExtension Deserialize(Stream stream)
        {
            using var reader = new BinaryReader(stream, Encoding.UTF8, true);
            var value = reader.ReadInt32();
            return new DynamicValueExtension<int>(
                DynamicValueType.Extension,
                value,
                EqualityComparer<int>.Default,
                extensionValue => extensionValue.ToString(),
                extensionValue => extensionValue.ToString(),
                ExtensionId
            );
        }
    }

    private sealed class CustomExtension(string extensionId) : IDynamicValueExtension
    {
        public DynamicValueType ValueType => DynamicValueType.Extension;
        public string ExtensionId { get; } = extensionId;
        public object Value => "payload";

        public bool IsEqualTo(IDynamicValueExtension other)
            => other is CustomExtension extension && ExtensionId == extension.ExtensionId;

        public int GetValueHashCode()
            => ExtensionId.GetHashCode(StringComparison.Ordinal);

        public string ToDisplayString()
            => Value.ToString()!;

        public string ToValueString()
            => Value.ToString()!;
    }

    private static DynamicValue TestNativeFunction(Fiber fiber, params DynamicValue[] args)
    {
        return 2137;
    }

    private static byte[] CreateChunkEnvelope(int length, byte[] payload)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            writer.Write((byte)DynamicValueType.Chunk);
            writer.Write(length);
            writer.Write(payload);
        }

        return stream.ToArray();
    }

    private static void AssertMalformedEmbeddedChunk(byte[] envelope)
    {
        using var stream = new MemoryStream(envelope);
        Should.Throw<SerializationException>(() => DynamicValue.Deserialize(stream));
    }
}