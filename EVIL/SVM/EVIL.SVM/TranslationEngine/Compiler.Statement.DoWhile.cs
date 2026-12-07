namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Statements;

public partial class Compiler
{
    protected override void Visit(DoWhileStatement doWhileStatement)
    {
        InNewLoopDo(Loop.LoopKind.DoWhile, doWhileStatement.Label?.Name, () =>
        {
            var bodyLabel = Loop.ExtraLabel;
            Chunk.UpdateLabel(bodyLabel, Chunk.CodeGenerator.IP);

            Visit(doWhileStatement.Statement);

            Chunk.UpdateLabel(Loop.StartLabel, Chunk.CodeGenerator.IP);
            
            EmitConditionBranch(
                doWhileStatement.Condition,
                bodyLabel,
                Loop.EndLabel,
                false
            );

            Chunk.UpdateLabel(Loop.EndLabel, Chunk.CodeGenerator.IP);
        }, true);
    }
}