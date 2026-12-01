namespace EVIL.Core.Grammar.StringInterpolation;

using System;
using System.Collections.Generic;
using System.Text;
using EVIL.Core.Diagnostics;
using EVIL.Core.Grammar.AST.Base;
using EVIL.Core.Grammar.AST.Expressions;

public static class InterpolatedStringParser
{
    public static List<InterpolatedSegment> ParseSegments(
        string templateString,
        SourceLocation location,
        Func<string, SourceLocation, Expression> parseExpression)
    {
        var segments = new List<InterpolatedSegment>();
        var currentLiteral = new StringBuilder();
        var i = 0;

        while (i < templateString.Length)
        {
            if (templateString[i] == '\\' 
                && i + 1 < templateString.Length 
                && templateString[i + 1] == '$')
            {
                currentLiteral.Append('$');
                i += 2;
                
                continue;
            }

            if (templateString[i] == '$' 
                && i + 1 < templateString.Length
                && templateString[i + 1] == '{')
            {
                var exprStart = i + 2;
                var braceDepth = 1;
                var j = exprStart;

                while (j < templateString.Length && braceDepth > 0)
                {
                    if (templateString[j] == '\\')
                    {
                        j++;

                        if (j < templateString.Length)
                        {
                            j++;
                        }

                        continue;
                    }

                    if (templateString[j] == '/' 
                        && j + 1 < templateString.Length 
                        && templateString[j + 1] == '/')
                    {
                        j += 2;

                        while (j < templateString.Length 
                               && templateString[j] != '\n')
                        {
                            j++;
                        }

                        continue;
                    }

                    if (templateString[j] == '/' 
                        && j + 1 < templateString.Length 
                        && templateString[j + 1] == '*')
                    {
                        j += 2;
                        while (j + 1 < templateString.Length 
                               && !(templateString[j] == '*' && templateString[j + 1] == '/'))
                        {
                            j++;
                        }

                        if (j + 1 < templateString.Length)
                        {
                            j += 2;
                        }

                        continue;
                    }

                    if (templateString[j] == '"' 
                        || templateString[j] == '\'')
                    {
                        var quote = templateString[j];
                        j++;

                        while (j < templateString.Length 
                                && templateString[j] != quote)
                        {
                            if (templateString[j] == '\\')
                            {
                                j++;
                            }

                            if (j < templateString.Length)
                            {
                                j++;
                            }
                        }

                        if (j < templateString.Length 
                            && templateString[j] == quote)
                        {
                            j++;
                        }

                        continue;
                    }

                    if (templateString[j] == '{')
                    {
                        braceDepth++;
                        j++;

                        continue;
                    }

                    if (templateString[j] == '}')
                    {
                        braceDepth--;

                        if (braceDepth == 0)
                        {
                            break;
                        }
                    }

                    j++;
                }

                if (braceDepth == 0)
                {
                    var exprSource = templateString.Substring(
                        exprStart, 
                        j - exprStart
                    );
                    
                    if (currentLiteral.Length > 0)
                    {
                        segments.Add(
                            new InterpolatedSegment(
                                InterpolatedSegmentKind.Literal,
                                currentLiteral.ToString()
                            )
                        );
                        
                        currentLiteral.Clear();
                    }

                    var expressionLocation = GetSourceLocation(
                        templateString,
                        location,
                        exprStart
                    );
                    
                    var exprNode = parseExpression(
                        exprSource,
                        expressionLocation
                    );

                    segments.Add(
                        new InterpolatedSegment(
                            InterpolatedSegmentKind.Expression,
                            exprSource,
                            exprNode
                        )
                    );

                    i = j + 1; /* skip closing '}' */
                    continue;
                }
            }

            if (templateString[i] == '$' 
                && i + 1 < templateString.Length 
                && (char.IsLetter(templateString[i + 1]) || templateString[i + 1] == '_'))
            {
                var idStart = i + 1;
                var j = idStart;

                while (j < templateString.Length 
                       && (char.IsLetterOrDigit(templateString[j]) || templateString[j] == '_'))
                {
                    j++;
                }

                var identifier = templateString.Substring(
                    idStart, 
                    j - idStart
                );
                
                var expressionLocation = GetSourceLocation(
                    templateString,
                    location,
                    idStart
                );

                if (currentLiteral.Length > 0)
                {
                    segments.Add(
                        new InterpolatedSegment(
                            InterpolatedSegmentKind.Literal, 
                            currentLiteral.ToString()
                        )
                    );
                    
                    currentLiteral.Clear();
                }

                var exprNode = new SymbolReferenceExpression(identifier)
                {
                    Location = expressionLocation with
                    {
                        EndLine = expressionLocation.Line,
                        EndColumn = expressionLocation.Column + identifier.Length,
                        Length = identifier.Length
                    }
                };
                
                segments.Add(
                    new InterpolatedSegment(
                        InterpolatedSegmentKind.Expression,
                        identifier,
                        exprNode
                    )
                );
                
                i = j;
                continue;
            }

            currentLiteral.Append(templateString[i]);
            i++;
        }

        if (currentLiteral.Length > 0)
        {
            segments.Add(
                new InterpolatedSegment(
                    InterpolatedSegmentKind.Literal,
                    currentLiteral.ToString()
                )
            );
        }

        return segments;
    }

    private static SourceLocation GetSourceLocation(
        string templateString,
        SourceLocation startLocation,
        int offset)
    {
        var location = startLocation with
        {
            Column = startLocation.Column + 1,
            Offset = startLocation.Offset + 1
        };

        for (var i = 0; i < offset; i++)
        {
            if (templateString[i] == '\n')
            {
                location = location with
                {
                    Line = location.Line + 1,
                    Column = 1,
                    Offset = location.Offset + 1
                };
            }
            else
            {
                location = location with
                {
                    Column = location.Column + 1,
                    Offset = location.Offset + 1
                };
            }
        }

        return location with
        {
            EndLine = 0,
            EndColumn = 0,
            Length = 0
        };
    }
}