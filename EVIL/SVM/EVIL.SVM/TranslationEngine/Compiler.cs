namespace EVIL.SVM.TranslationEngine;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EVIL.Core.Analysis;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Constants;
using EVIL.Core.Grammar.AST.Expressions;
using EVIL.Core.Grammar.AST.Miscellaneous;
using EVIL.Core.Grammar.AST.Statements;
using EVIL.Core.Lexical;
using EVIL.SVM.ExecutionEngine.Diagnostics;
using EVIL.SVM.TranslationEngine.Diagnostics;
using EVIL.SVM.TranslationEngine.Optimization;
using EVIL.SVM.TranslationEngine.Optimization.Optimizers;
using EVIL.SVM.TranslationEngine.Repl;
using EVIL.SVM.TranslationEngine.Scoping;
using EVIL.VM.VIK.TypeSystem;
using DynamicValueType = EVIL.VM.VIK.TypeSystem.DynamicValueType;

public partial class Compiler : AstVisitor
{
    private Chunk _rootChunk = null!;
    private Dictionary<string, Symbol>? _replSymbols;
    private ExpressionStatement? _replExpressionStatement;
    private bool _suppressDebugRecords;

    private readonly Stack<Chunk> _chunks = [];
    private readonly Dictionary<string, List<AttributeProcessor>> _attributeProcessors = [];
    private readonly Stack<(Chunk Chunk, int RegionId)> _blockProtectors = [];
    private readonly Stack<Loop> _loopDescent = [];
    private readonly List<Scope> _closedScopes = [];

    private Scope CurrentScope
    {
        get
        {
            if (_closedScopes.Count == 0)
            {
                throw new InvalidOperationException("Internal error: no scopes defined.");
            }

            return _closedScopes[0];
        }

        set
        {
            if (_closedScopes.Count == 0)
            {
                throw new InvalidOperationException("Internal error: no scopes defined");
            }

            _closedScopes[0] = value;
        }
    }

    private Chunk Chunk => _chunks.Peek();
    private Loop Loop => _loopDescent.Peek();
    private (Chunk Chunk, int RegionId) BlockProtector => _blockProtectors.Peek();

    private SourceLocation CurrentLocation { get; set; } = SourceLocation.None;

    public string CurrentFileName { get; private set; } = string.Empty;

    public CompilerOptions Options { get; }
    public CompilerLog Log { get; }
    public AnalyzerDriver AnalyzerDriver { get; set; }
    public bool HasReplResult { get; private set; }

    public Compiler(CompilerOptions? compilerOptions = null)
    {
        Options = (compilerOptions ??= CompilerOptions.Default);
        AnalyzerDriver = AnalyzerDriver.CreateDefault(Options.BuiltInSymbols);
        Log = new CompilerLog(this);
    }

    public Chunk Compile(string source, string fileName = "")
    {
        CurrentFileName = fileName;
        HasReplResult = false;

        var parser = new Parser(Log, fileName)
        {
            MaxErrors = Options.MaxErrors
        };

        try
        {
            var program = parser.Parse(source);

            if (Log.HasErrors)
            {
                throw new CompilerException(Log);
            }

            var chunk = Compile(program, fileName);

            if (Log.HasErrors)
            {
                throw new CompilerException(Log);
            }

            return chunk;
        }
        catch (LexerException le)
        {
            Log.TerminateWithFatal(
                CompilerDiagnostics.LexicalError.Create(
                    le.Location with { FilePath = CurrentFileName },
                    le.Message
                ),
                innerException: le
            );
        }
        catch (ParserException pe)
        {
            Log.TerminateWithFatal(
                CompilerDiagnostics.SyntaxError.Create(
                    pe.Location with { FilePath = CurrentFileName },
                    pe.Message
                ),
                innerException: pe
            );
        }

        // Dummy return to keep compiler happy.
        return null!;
    }

    public Chunk Compile(ProgramNode programNode, string fileName = "")
    {
        CurrentFileName = fileName;
        HasReplResult = false;
        _closedScopes.Clear();
        _chunks.Clear();

        if (Options.EnableAnalyzers)
        {
            AnalyzerDriver.Analyze(programNode, CurrentFileName, Log);
        }

        var chunk = InRootChunkDo(
            () => Visit(programNode)
        );
        
        if (Options.OptimizeCodeGeneration)
        {
            var optimizers = DefaultBytecodeOptimizers
                .Create()
                .Concat(Options.BytecodeOptimizers);
            
            new BytecodeOptimizerPipeline(optimizers)
                .Optimize(chunk);
        }

        return chunk;
    }

    public Chunk CompileForRepl(
        ProgramNode programNode,
        ReplCompilerSession session,
        string fileName = "")
    {
        Log.Clear();
        var replSymbols = session.CreateSnapshot();
        _replSymbols = replSymbols;
        
        if (programNode.Statements is [ExpressionStatement expressionStatement])
        {
            _replExpressionStatement = expressionStatement.Expression is not (
                AssignmentExpression 
                or IncrementationExpression 
                or DecrementationExpression
            ) ? expressionStatement 
              : null;
        }

        try
        {
            var chunk = Compile(programNode, fileName);

            if (Log.HasErrors)
            {
                throw new CompilerException(Log);
            }

            session.Commit(replSymbols);
            HasReplResult = _replExpressionStatement != null;
            return chunk;
        }
        finally
        {
            _replSymbols = null;
            _replExpressionStatement = null;
        }
    }
    
    public ReplCompilerSession CreateReplSession()
        => new(this);

    private SourceLocation GetLocation(AstNode node)
        => node.Location with { FilePath = CurrentFileName };

    private SourceLocation GetLocation(SourceLocation location)
        => location with { FilePath = CurrentFileName };

    private void OnChunkOpCodeEmitted(int ip, OpCode opCode)
    {
        if (!_suppressDebugRecords)
        {
            Chunk.DebugDatabase.AddDebugRecord(GetLocation(CurrentLocation), ip);
        }
    }

    private Chunk InRootChunkDo(Action action)
    {
        var sourceName = Path.GetFileName(CurrentFileName.Replace('\\', Path.DirectorySeparatorChar));
        var chunkName = string.IsNullOrEmpty(sourceName)
            ? "!_root_chunk"
            : $"!_root_chunk!{sourceName}";

        _rootChunk = new Chunk(chunkName);
        _rootChunk.DebugDatabase.DefinedAt = new SourceLocation(CurrentFileName, -1, 0);
        _rootChunk.CodeGenerator.OpCodeEmitted = OnChunkOpCodeEmitted;

        _chunks.Push(_rootChunk);
        try
        {
            InNewClosedScopeDo(action);
            FinalizeChunk();

            return _rootChunk;
        }
        finally
        {
            _chunks.Pop();
        }
    }

    private void InNewLocalScopeDo(Action action)
    {
        var previousScope = CurrentScope;
        CurrentScope = previousScope.Descend();
        try
        {
            action();
        }
        finally
        {
            CurrentScope = previousScope;
        }
    }

    private void InNewClosedScopeDo(Action action)
    {
        _closedScopes.Insert(0, Scope.CreateRoot(Chunk, _replSymbols));
        try
        {
            action();
        }
        finally
        {
            _closedScopes.RemoveAt(0);
        }
    }

    private int InAnonymousSubChunkDo(Action action)
    {
        var result = Chunk.AllocateAnonymousSubChunk();
        result.SubChunk.DebugDatabase.DefinedAt = new SourceLocation(CurrentFileName, -1, 0);
        result.SubChunk.CodeGenerator.OpCodeEmitted = OnChunkOpCodeEmitted;

        _chunks.Push(result.SubChunk);
        try
        {
            action();
        }
        finally
        {
            _chunks.Pop();
        }

        return result.Id;
    }

    private int InNamedSubChunkDo(
        string name,
        Action action,
        out bool wasReplaced,
        out Chunk replacedChunk,
        bool allocateNewVersionOnRedefinition = false
    )
    {
        var result = Chunk.AllocateNamedSubChunk(
            name,
            allocateNewVersionOnRedefinition,
            out wasReplaced,
            out replacedChunk
        );
        result.SubChunk.DebugDatabase.DefinedAt = new SourceLocation(CurrentFileName, -1, 0);
        result.SubChunk.CodeGenerator.OpCodeEmitted = OnChunkOpCodeEmitted;

        _chunks.Push(result.SubChunk);
        try
        {
            action();
        }
        finally
        {
            _chunks.Pop();
        }

        return result.Id;
    }

    private void InNewLoopDo(Loop.LoopKind kind, string? name, Action action, bool needsExtraLabel)
    {
        _loopDescent.Push(new Loop(Chunk, kind, needsExtraLabel, name));
        try
        {
            action();
        }
        finally
        {
            _loopDescent.Pop();
        }
    }
    
    private Loop ResolveLoop(IdentifierNode? label, AstNode statement, string keyword)
    {
        if (_loopDescent.Count == 0 || !ReferenceEquals(Loop.Chunk, Chunk))
        {
            Log.TerminateWithFatal(
                CompilerDiagnostics.UnexpectedSyntaxNode.Create(
                    GetLocation(statement),
                    keyword
                )
            );
        }

        if (label == null)
        {
            return Loop;
        }

        var target = _loopDescent.FirstOrDefault(loop =>
            ReferenceEquals(loop.Chunk, Chunk)
            && loop.Name == label.Name
        );

        if (target == null)
        {
            Log.TerminateWithFatal(
                CompilerDiagnostics.UnknownLoopLabel.Create(
                    GetLocation(label),
                    label.Name
                )
            );
        }

        return target;
    }

    private void CloseEachLoopsUntil(Loop target)
    {
        foreach (var loop in _loopDescent)
        {
            if (ReferenceEquals(loop, target))
            {
                break;
            }

            if (loop.Kind == Loop.LoopKind.Each)
            {
                Chunk.CodeGenerator.Emit(OpCode.EEND);
            }
        }
    }

    private void MarkStatementBoundary(Statement stmt)
    {
        if (_chunks.Count > 0)
        {
            var currentIP = Chunk.CodeGenerator.IP;
            Chunk.DebugDatabase.AddStatementRecord(
                currentIP,
                GetLocation(stmt),
                isStepBoundary: true
            );
        }
    }

    public void RegisterAttributeProcessor(string attributeName, AttributeProcessor processor)
    {
        if (!_attributeProcessors.TryGetValue(attributeName, out var list))
        {
            list = [];

            _attributeProcessors.Add(
                attributeName,
                list
            );
        }

        list.Add(processor);
    }

    private DynamicValue ExtractConstantValueFrom(AstNode valueNode)
    {
        switch (valueNode)
        {
            case BooleanConstant boolConst:
                return boolConst.Value;

            case NilConstant:
                return DynamicValue.Nil;

            case NumberConstant numConst:
                return numConst.Value;

            case StringConstant stringConst:
                return stringConst.Value;

            case TypeCodeConstant typeCodeConst:
                return (DynamicValueType)typeCodeConst.Value;

            default:
            {
                Log.TerminateWithInternalFailure(
                    CompilerDiagnostics.InternalCompilerError.Create(
                        GetLocation(valueNode),
                        $"Unexpected constant value node type '{valueNode.GetType().FullName}'."
                    ),
                    dummyReturn: DynamicValue.Zero
                );

                // Dummy return to keep compiler happy.
                return DynamicValue.Zero;
            }
        }
    }
}