#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Text.RegularExpressions;
using DotNetSourceGeneratorToolkit.Domain;
using DotNetSourceGeneratorToolkit.Exceptions;
using Microsoft.Extensions.Logging;

namespace DotNetSourceGeneratorToolkit.Infrastructure;

/// <summary>
/// Analyzes C# source files using Regex patterns to extract entity definitions
/// including class names, properties, and metadata.
/// </summary>
public sealed class EntityAnalyzer : IEntityAnalyzer
{
    private readonly ILogger<EntityAnalyzer> _logger;

    public EntityAnalyzer(ILogger<EntityAnalyzer> logger)
    {
        _logger = logger;
    }

    public async Task<IEnumerable<Entity>> AnalyzeFileAsync(string filePath, string content)
    {
        if (string.IsNullOrEmpty(content))
            return [];

        _logger.LogInformation("Analyzing file: {FilePath}", filePath);

        var entities = new List<Entity>();

        try
        {
            // Extract namespace
            var namespaceMatch = Regex.Match(content, @"namespace\s+([\w.]+)");
            var fileNamespace = namespaceMatch.Success ? namespaceMatch.Groups[1].Value : "UnknownNamespace";

            // Find all public classes
            var classMatches = Regex.Matches(content, @"(?:public\s+)?(?:partial\s+)?(?:abstract\s+)?(?:sealed\s+)?class\s+(\w+)\s*(?::\s*([^{]+))?\s*{", RegexOptions.Multiline);

            foreach (Match classMatch in classMatches)
            {
                var className = classMatch.Groups[1].Value;
                var baseClass = classMatch.Groups[2].Value?.Trim();

                _logger.LogInformation("Found class: {ClassName}", className);

                var entity = new Entity
                {
                    Name = className,
                    Namespace = fileNamespace,
                    BaseClass = baseClass,
                };

                // Extract properties — the \?? at the end of the type group captures nullable
                // annotations such as `AddressRecord?` so they are not silently dropped.
                var propPattern = @"public\s+(\w+(?:<[^>]+>)?\??)\s+(\w+)\s*{\s*get;?\s*set;?\s*}";
                // Search only inside this class's braces, from the '{' matched above to its closing '}'.
                var bodyStart = classMatch.Index + classMatch.Length - 1;
                var bodyEnd = FindClosingBrace(content, bodyStart);
                var classBody = content[bodyStart..(bodyEnd + 1)];
                var propMatches = Regex.Matches(classBody, propPattern);

                foreach (Match propMatch in propMatches)
                {
                    var rawPropType = propMatch.Groups[1].Value;
                    var propName = propMatch.Groups[2].Value;
                    var isNullable = rawPropType.EndsWith('?');
                    // Store the base type without the nullable suffix; IsNullable carries that flag.
                    var propType = isNullable ? rawPropType[..^1] : rawPropType;

                    var property = new EntityProperty
                    {
                        Name = propName,
                        Type = propType,
                        IsNullable = isNullable,
                        IsRequired = !isNullable,
                    };

                    entity.AddProperty(property);
                }

                // Extract attributes
                entity.Attributes.AddRange(GetAttributesAbove(content, classMatch.Index));

                entities.Add(entity);
            }

            _logger.LogInformation("Extracted {Count} entities from file", entities.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing file: {FilePath}", filePath);
            throw new EntityAnalysisException($"Failed to analyze file {filePath}", ex);
        }

        return await Task.FromResult(entities);
    }

    public async Task<Entity> ParseClassAsync(string className, string classContent, string fileNamespace)
    {
        if (string.IsNullOrWhiteSpace(className))
            throw new ArgumentNullException(nameof(className));

        if (string.IsNullOrWhiteSpace(classContent))
            throw new ArgumentNullException(nameof(classContent));

        _logger.LogInformation("Parsing class: {ClassName}", className);

        var entity = new Entity
        {
            Name = className,
            Namespace = fileNamespace,
        };

        // Extract properties — the \?? at the end of the type group captures nullable
        // annotations such as `AddressRecord?` so they are not silently dropped.
        var propPattern = @"(?:\w+\s+)?public\s+(\w+(?:<[^>]+>)?\??)\s+(\w+)\s*{\s*get;?\s*set;?\s*}";
        var matches = Regex.Matches(classContent, propPattern);

        foreach (Match match in matches)
        {
            var rawType = match.Groups[1].Value;
            var name = match.Groups[2].Value;
            var isNullable = rawType.EndsWith('?');
            var type = isNullable ? rawType[..^1] : rawType;

            var property = new EntityProperty
            {
                Name = name,
                Type = type,
                IsNullable = isNullable,
                IsRequired = !isNullable,
            };

            entity.AddProperty(property);
        }

        return await Task.FromResult(entity);
    }

    /// <summary>
    /// Returns the index of the '}' that closes the '{' at <paramref name="openIndex"/>.
    /// Braces inside string literals and comments are counted as well.
    /// </summary>
    /// <returns>The closing brace index, or the last index of the content if it is never closed.</returns>
    private static int FindClosingBrace(string content, int openIndex)
    {
        var depth = 0;

        for (var i = openIndex; i < content.Length; i++)
        {
            if (content[i] == '{')
                depth++;
            else if (content[i] == '}' && --depth == 0)
                return i;
        }

        return content.Length - 1;
    }

    /// <summary>
    /// Collects attribute names from the consecutive attribute lines directly above a declaration.
    /// Scanning stops at the first line that does not start with '[', so attributes on earlier
    /// members or classes are not returned.
    /// </summary>
    private static List<string> GetAttributesAbove(string content, int declarationIndex)
    {
        var attrPattern = @"\[(\w+(?:\([^)]*\))?)\]";
        var attributeLines = new List<string>();
        var lines = content[..declarationIndex].Split('\n');

        // The last segment is the text on the declaration's own line before it; it is not an attribute line.
        for (var i = lines.Length - 2; i >= 0; i--)
        {
            var line = lines[i].Trim();

            if (!line.StartsWith('['))
                break;

            attributeLines.Insert(0, line);
        }

        var attributes = new List<string>();

        foreach (var line in attributeLines)
        {
            foreach (Match attrMatch in Regex.Matches(line, attrPattern))
                attributes.Add(attrMatch.Groups[1].Value);
        }

        return attributes;
    }
}


