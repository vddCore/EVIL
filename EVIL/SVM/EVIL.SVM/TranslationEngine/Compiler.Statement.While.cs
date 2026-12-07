namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Statements;
using EVIL.SVM.ExecutionEngine.Diagnostics;

public partial class Compiler
{
    protected override void Visit(WhileStatement whileStatement)
    {
        InNewLoopDo(Loop.LoopKind.While, whileStatement.Label?.Name, () =>
        {
            var bodyLabel = Chunk.CreateLabel();
            
            EmitConditionBranch(
                whileStatement.Condition,
                bodyLabel,
                Loop.EndLabel,
                true
            );

            Chunk.UpdateLabel(bodyLabel, Chunk.CodeGenerator.IP);
            Visit(whileStatement.Statement);
            Chunk.CodeGenerator.Emit(OpCode.JUMP, Loop.StartLabel);

            Chunk.UpdateLabel(Loop.EndLabel, Chunk.CodeGenerator.IP);
        }, false);
    }
}