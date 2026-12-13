namespace EVIL.SVM.TranslationEngine;

using EVIL.Core.Grammar.AST.Miscellaneous;

public partial class Compiler
{
    protected override void Visit(AttributeListNode attributeList)
    {
        for (var i = 0; i < attributeList.Attributes.Count; i++)
        {
            Visit(attributeList.Attributes[i]);
        }
    }
}