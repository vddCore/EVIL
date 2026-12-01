namespace EVIL.Core.Grammar.AST.Base;

using System.Collections.Generic;
using EVIL.Core.Diagnostics;

public abstract class AstNode
{
    private readonly Dictionary<string, object> _tags = [];
    private SourceLocation _location = SourceLocation.None;

    public SourceLocation Location
    {
        get => _location;
        set => _location = MergeLocation(value, _location);
    }
        
    public AstNode? Parent { get; set; }

    public bool IsConstant => this is ConstantExpression;

    public T SetTag<T>(string key, T value) where T : notnull
        => (T)(_tags[key] = value);

    public T GetTag<T>(string key)
        => (T)_tags[key];
    
    public void DeleteTag(string key)
        => _tags.Remove(key);

    public bool HasTag(string tag) 
        => _tags.ContainsKey(tag);
    
    internal T CopyMetadata<T>(AstNode from) where T : AstNode
    {
        _location = from.Location;
        Parent = from.Parent;

        return (T)this;
    }
    
    protected void Reparent(IEnumerable<AstNode?> nodes)
        => Reparent([..nodes]);
        
    protected void Reparent(params AstNode?[] nodes)
    {
        foreach (var node in nodes)
        {
            if (node != null)
            {
                node!.Parent = this;

                if (!Location.HasLocation && node.Location.HasLocation)
                {
                    Location = node.Location;
                }
                else if (node.Location.EndLine > Location.EndLine
                         || node.Location.EndLine == Location.EndLine
                         && node.Location.EndColumn > Location.EndColumn)
                {
                    _location = MergeLocation(Location, node.Location);
                }
            }
        }
    }

    private static SourceLocation MergeLocation(SourceLocation location, SourceLocation other)
    {
        if (other.EndLine > location.EndLine
            || other.EndLine == location.EndLine
            && other.EndColumn > location.EndColumn)
        {
            var endOffset = other.Offset + other.Length;

            return location with
            {
                EndLine = other.EndLine,
                EndColumn = other.EndColumn,
                Length = endOffset >= location.Offset
                    ? endOffset - location.Offset
                    : location.Length
            };
        }

        return location;
    }
}