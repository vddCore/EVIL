namespace EVIL.SVM.TranslationEngine.Optimization;

internal sealed record InstructionRewriteRecord(
    int StartIndex,
    int Count,
    byte[] Code
);
