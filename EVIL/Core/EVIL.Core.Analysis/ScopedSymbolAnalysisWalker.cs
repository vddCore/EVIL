namespace EVIL.Core.Analysis;

using System.Collections.Generic;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Grammar.AST.Statements;

internal sealed class ScopedSymbolAnalysisWalker : AstWalker
{
    private sealed class Scope
    {
        public List<ScopedSymbolFact> Symbols { get; } = [];
    }

    private readonly string _filePath;
    private readonly Stack<Scope> _scopes = new();
    private readonly List<ScopedSymbolFact> _symbols = [];
    private int _functionDepth;

    public IReadOnlyList<ScopedSymbolFact> Symbols => _symbols;

    public ScopedSymbolAnalysisWalker(string filePath)
    {
        _filePath = filePath;
    }

    public override void Visit(ProgramNode programNode)
    {
        _scopes.Push(new Scope());
        base.Visit(programNode);
        CloseScope();
    }

    protected override void Visit(BlockStatement blockStatement)
    {
        _scopes.Push(new Scope());
        base.Visit(blockStatement);
        CloseScope();
    }

    protected override void Visit(FnStatement fnStatement)
    {
        OpenFunctionScope();
        AddParameters(fnStatement.ParameterList);
        base.Visit(fnStatement);
        CloseFunctionScope();
    }

    protected override void Visit(FnTargetedStatement fnTargetedStatement)
    {
        if (fnTargetedStatement.PrimaryTarget is IdentifierNode identifier)
        {
            RecordUse(
                identifier.Name,
                identifier.Location with { FilePath = _filePath },
                ScopedSymbolUseKind.Read
            );
        }
        else
        {
            Visit(fnTargetedStatement.PrimaryTarget);
        }

        OpenFunctionScope();
        AddParameters(fnTargetedStatement.ParameterList);

        if (fnTargetedStatement.ParameterList != null)
        {
            Visit(fnTargetedStatement.ParameterList);
        }

        Visit(fnTargetedStatement.InnerStatement);

        if (fnTargetedStatement.AttributeList != null)
        {
            Visit(fnTargetedStatement.AttributeList);
        }

        CloseFunctionScope();
    }

    protected override void Visit(FnIndexedStatement fnIndexedStatement)
    {
        Visit(fnIndexedStatement.Indexer);

        OpenFunctionScope();
        AddParameters(fnIndexedStatement.ParameterList);

        if (fnIndexedStatement.ParameterList != null)
        {
            Visit(fnIndexedStatement.ParameterList);
        }

        Visit(fnIndexedStatement.InnerStatement);

        if (fnIndexedStatement.AttributeList != null)
        {
            Visit(fnIndexedStatement.AttributeList);
        }

        CloseFunctionScope();
    }

    protected override void Visit(FnExpression fnExpression)
    {
        OpenFunctionScope();
        AddParameters(fnExpression.ParameterList);
        base.Visit(fnExpression);
        CloseFunctionScope();
    }

    protected override void Visit(SelfFnExpression selfFnExpression)
    {
        OpenFunctionScope();
        AddParameters(selfFnExpression.ParameterList);
        base.Visit(selfFnExpression);
        CloseFunctionScope();
    }

    protected override void Visit(ValStatement valStatement)
    {
        foreach (var identifier in valStatement.DeclaredIdentifiers)
        {
            AddSymbol(identifier.Name, identifier, ScopedSymbolKind.Local);
        }

        base.Visit(valStatement);
    }

    protected override void Visit(SymbolReferenceExpression symbolReferenceExpression)
    {
        RecordUse(
            symbolReferenceExpression.Identifier,
            symbolReferenceExpression.Location with { FilePath = _filePath },
            ScopedSymbolUseKind.Read
        );
        base.Visit(symbolReferenceExpression);
    }

    protected override void Visit(AssignmentExpression assignmentExpression)
    {
        if (assignmentExpression.Left is SymbolReferenceExpression symbolReference)
        {
            RecordUse(
                symbolReference.Identifier,
                symbolReference.Location with { FilePath = _filePath },
                assignmentExpression.OperationType == AssignmentOperationType.Direct
                    ? ScopedSymbolUseKind.Write
                    : ScopedSymbolUseKind.ReadWrite
            );
        }
        else
        {
            Visit(assignmentExpression.Left);
        }

        Visit(assignmentExpression.Right);
    }

    protected override void Visit(IncrementationExpression incrementationExpression)
    {
        if (incrementationExpression.Target is SymbolReferenceExpression symbolReference)
        {
            RecordUse(
                symbolReference.Identifier,
                symbolReference.Location with { FilePath = _filePath },
                ScopedSymbolUseKind.ReadWrite
            );
        }
        else
        {
            Visit(incrementationExpression.Target);
        }
    }

    protected override void Visit(DecrementationExpression decrementationExpression)
    {
        if (decrementationExpression.Target is SymbolReferenceExpression symbolReference)
        {
            RecordUse(
                symbolReference.Identifier,
                symbolReference.Location with { FilePath = _filePath },
                ScopedSymbolUseKind.ReadWrite
            );
        }
        else
        {
            Visit(decrementationExpression.Target);
        }
    }

    private void AddParameters(ParameterList? parameterList)
    {
        if (parameterList == null)
        {
            return;
        }

        foreach (var parameter in parameterList.Parameters)
        {
            AddSymbol(
                parameter.Identifier.Name,
                parameter.Identifier,
                ScopedSymbolKind.Parameter,
                isOptional: parameter.Initializer != null,
                isReadWrite: parameter.ReadWrite
            );
        }
    }

    private void AddSymbol(
        string name,
        IdentifierNode identifier,
        ScopedSymbolKind kind,
        bool isOptional = false,
        bool isReadWrite = false)
    {
        var symbol = new ScopedSymbolFact(
            name,
            identifier.Location with { FilePath = _filePath },
            kind,
            isOptional,
            isReadWrite,
            _functionDepth
        );

        _scopes.Peek().Symbols.Add(symbol);
        _symbols.Add(symbol);
    }

    private void RecordUse(string name, SourceLocation location, ScopedSymbolUseKind kind)
    {
        FindSymbol(name)?.AddUse(
            location,
            kind,
            _functionDepth
        );
    }

    private ScopedSymbolFact? FindSymbol(string name)
    {
        foreach (var scope in _scopes)
        {
            for (var index = scope.Symbols.Count - 1; index >= 0; index--)
            {
                if (scope.Symbols[index].Name == name)
                {
                    return scope.Symbols[index];
                }
            }
        }

        return null;
    }

    private void CloseScope()
    {
        _scopes.Pop();
    }

    private void OpenFunctionScope()
    {
        _functionDepth++;
        _scopes.Push(new Scope());
    }

    private void CloseFunctionScope()
    {
        CloseScope();
        _functionDepth--;
    }
}