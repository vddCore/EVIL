namespace EVIL.SVM.ExecutionEngine.Serialization;

public readonly record struct BinaryChunkSection(
    ushort Tag,
    byte[] Data
);
