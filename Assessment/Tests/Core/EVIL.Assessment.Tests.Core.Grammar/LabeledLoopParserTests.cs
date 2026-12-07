namespace EVIL.Assessment.Tests.Core.Grammar;

using EVIL.Core.Grammar.AST.Statements;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class LabeledLoopParserTests : ParserTestBase
{
    [TestCase("while (true)::loop {}")]
    [TestCase("do::loop {} while (true);")]
    [TestCase("for (rw val i = 0; true; i = i)::loop {}")]
    [TestCase("each (rw val key : source)::loop {}")]
    public void Parse_LabeledLoop_PreservesNameAndSourceLocation(string source)
    {
        var statement = BuildProgramTree(source).Statements[0];
        var label = statement switch
        {
            WhileStatement whileStatement => whileStatement.Label,
            DoWhileStatement doWhileStatement => doWhileStatement.Label,
            ForStatement forStatement => forStatement.Label,
            EachStatement eachStatement => eachStatement.Label,
            _ => null
        };

        label.ShouldNotBeNull();
        label!.Name.ShouldBe("loop");

        var labelOffset = source.IndexOf("::") + 2;
        label.Location.Line.ShouldBe(1);
        label.Location.Column.ShouldBe(labelOffset + 1);
        label.Location.EndLine.ShouldBe(1);
        label.Location.EndColumn.ShouldBe(labelOffset + 5);
        label.Location.Offset.ShouldBe(labelOffset);
        label.Location.Length.ShouldBe(4);
    }

    [Test]
    public void Parse_LabeledAndUnlabeledTransfers_PreservesLabelsAndLocations()
    {
        const string source = "while (true) { break target; skip target; break; skip; }";
        var loop = BuildProgramTree(source).Statements[0].ShouldBeOfType<WhileStatement>();
        var body = loop.Statement.ShouldBeOfType<BlockStatement>();
        var breakStatement = body.Statements[0].ShouldBeOfType<BreakStatement>();
        var skipStatement = body.Statements[1].ShouldBeOfType<SkipStatement>();
        var unlabeledBreak = body.Statements[2].ShouldBeOfType<BreakStatement>();
        var unlabeledSkip = body.Statements[3].ShouldBeOfType<SkipStatement>();

        breakStatement.Label!.Name.ShouldBe("target");
        skipStatement.Label!.Name.ShouldBe("target");
        breakStatement.Label.Location.Offset.ShouldBe(source.IndexOf("break target") + "break ".Length);
        skipStatement.Label.Location.Offset.ShouldBe(source.IndexOf("skip target") + "skip ".Length);
        unlabeledBreak.Label.ShouldBeNull();
        unlabeledSkip.Label.ShouldBeNull();
    }
}