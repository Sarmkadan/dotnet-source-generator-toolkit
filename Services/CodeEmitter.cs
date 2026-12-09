#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using DotNetSourceGeneratorToolkit.Domain;

namespace DotNetSourceGeneratorToolkit.Services;

/// <summary>
/// Helper class for generating C# code with consistent formatting and structure.
/// Provides reusable static methods for common code patterns (file headers, namespace
/// wrappers, usings declarations) and, through <see cref="CodeEmitterBuilder"/>, an
/// instance that emits a complete source file from a validated configuration.
/// </summary>
internal sealed class CodeEmitter
{
    private readonly Settings _settings;

    /// <summary>
    /// Creates an emitter from an already validated configuration.
    /// Use <see cref="CodeEmitterBuilder"/> rather than calling this directly.
    /// </summary>
    /// <param name="settings">The validated emission settings.</param>
    internal CodeEmitter(Settings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
    }

    /// <summary>
    /// Immutable configuration consumed by <see cref="CodeEmitter"/>.
    /// </summary>
    /// <param name="Namespace">Target namespace (already validated).</param>
    /// <param name="Usings">Using directive namespaces, emitted in order as <c>using X;</c>.</param>
    /// <param name="Options">Nullable context, namespace style, indentation, header and attribute options.</param>
    /// <param name="Class">Optional class wrapper; when null, members are emitted directly into the namespace.</param>
    /// <param name="Members">Member or raw code snippets.</param>
    /// <param name="Author">Author text used by the header comment.</param>
    /// <param name="Description">Optional description used by the header comment.</param>
    /// <param name="GeneratorName">Generator name used by the [GeneratedCode] attribute.</param>
    /// <param name="GeneratorVersion">Generator version used by the [GeneratedCode] attribute.</param>
    internal sealed record Settings(
        string Namespace,
        IReadOnlyList<string> Usings,
        GenerationOptions Options,
        ClassSettings? Class,
        IReadOnlyList<string> Members,
        string Author,
        string? Description,
        string GeneratorName,
        string GeneratorVersion);

    /// <summary>
    /// Class wrapper settings used when a <see cref="Settings"/> declares a class.
    /// </summary>
    /// <param name="Name">Class name.</param>
    /// <param name="Modifiers">Space-separated modifiers, e.g. "public sealed".</param>
    /// <param name="BaseTypes">Base types and interfaces.</param>
    /// <param name="Documentation">Optional single-line XML summary.</param>
    internal sealed record ClassSettings(
        string Name,
        string Modifiers,
        IReadOnlyList<string> BaseTypes,
        string? Documentation);

    /// <summary>
    /// Emits the complete source file described by this emitter's configuration.
    /// Output order: langversion, nullable, header, [GeneratedCode], usings, namespace.
    /// </summary>
    /// <returns>The formatted source file.</returns>
    public string Emit()
    {
        var options = _settings.Options;
        var lines = new List<string>();

        var langVersionDirective = options.GetLangVersionDirective();
        if (!string.IsNullOrEmpty(langVersionDirective))
        {
            lines.Add(langVersionDirective);
        }

        var nullableDirective = options.GetNullableDirective();
        if (!string.IsNullOrEmpty(nullableDirective))
        {
            lines.Add(nullableDirective);
        }

        var header = options.GetHeaderComment(_settings.Author, _settings.Description ?? string.Empty);
        if (!string.IsNullOrEmpty(header))
        {
            lines.Add(header);
        }

        lines.Add(string.Join(Environment.NewLine, _settings.Usings.Select(u => "using " + u + ";")));
        lines.Add(string.Empty);
        lines.Add(EmitNamespace());

        return string.Join(Environment.NewLine, lines);
    }

    private string EmitNamespace()
    {
        var ns = _settings.Namespace;

        if (_settings.Options.NamespaceStyle == NamespaceStyle.FileScoped)
        {
            return "namespace " + ns + ";" + Environment.NewLine + EmitBody(0);
        }

        return "namespace " + ns + Environment.NewLine +
               "{" + Environment.NewLine +
               EmitBody(1) + Environment.NewLine +
               "}";
    }

    private string EmitBody(int classLevel)
    {
        if (_settings.Class is not null)
        {
            return EmitClass(_settings.Class, classLevel);
        }

        // Raw members: the [GeneratedCode] attribute applies to the first declaration in the snippet.
        if (_settings.Members.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, GeneratedCodeLines(string.Empty).Concat(_settings.Members));
    }

    /// <summary>
    /// Returns the [GeneratedCode] attribute as indented lines, or none when the options disable it.
    /// Preprocessor directives (conditional mode) stay at column 0.
    /// </summary>
    private IEnumerable<string> GeneratedCodeLines(string indent)
    {
        var text = _settings.Options.GetGeneratedCodeAttribute(_settings.GeneratorName, _settings.GeneratorVersion);

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.Length == 0)
            {
                continue;
            }

            yield return line.StartsWith('#') ? line : indent + line;
        }
    }

    private string EmitClass(ClassSettings cls, int level)
    {
        var indent = Indent(level);
        var memberIndent = Indent(level + 1);
        var lines = new List<string>();

        if (!string.IsNullOrWhiteSpace(cls.Documentation))
        {
            lines.Add(indent + "/// <summary>");
            lines.Add(indent + "/// " + cls.Documentation);
            lines.Add(indent + "/// </summary>");
        }

        var declaration = indent + cls.Modifiers + " class " + cls.Name;
        if (cls.BaseTypes.Count > 0)
        {
            declaration += " : " + string.Join(", ", cls.BaseTypes.Select(FormatTypeName));
        }

        lines.AddRange(GeneratedCodeLines(indent));
        lines.Add(declaration);
        lines.Add(indent + "{");

        for (var i = 0; i < _settings.Members.Count; i++)
        {
            if (i > 0)
            {
                lines.Add(string.Empty);
            }

            foreach (var rawLine in _settings.Members[i].Split('\n'))
            {
                var line = rawLine.TrimEnd('\r');
                lines.Add(string.IsNullOrWhiteSpace(line) ? string.Empty : memberIndent + line);
            }
        }

        lines.Add(indent + "}");

        return string.Join(Environment.NewLine, lines);
    }

    private string Indent(int level) => new string(' ', level * _settings.Options.IndentSize);

    /// <summary>
    /// Generates the standard file header with author information and copyright.
    /// </summary>
    /// <param name="author">The author name and website.</param>
    /// <param name="description">Optional description of the generated file.</param>
    /// <returns>Formatted file header as a string.</returns>
    public static string GenerateFileHeader(string author = "Vladyslav Zaiets | https://sarmkadan.com", string description = null)
    {
        var lines = new List<string>
        {
            "// =============================================================================",
            "// Author: " + author,
            "// CTO & Software Architect",
            "// ============================================================================="
        };

        if (!string.IsNullOrWhiteSpace(description))
        {
            lines.Add("//");
            lines.Add("// " + description);
        }

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Generates the standard file header with author information and copyright using GenerationOptions.
    /// </summary>
    /// <param name="options">Generation options controlling header format.</param>
    /// <param name="author">The author name and website.</param>
    /// <param name="description">Optional description of the generated file.</param>
    /// <returns>Formatted file header as a string.</returns>
    public static string GenerateFileHeader(GenerationOptions options, string author = "Vladyslav Zaiets | https://sarmkadan.com", string description = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options.GetHeaderComment(author, description);
    }

    /// <summary>
    /// Generates the standard usings block for generator service files.
    /// </summary>
    /// <param name="additionalUsings">Additional using directives to include.</param>
    /// <returns>Formatted usings block as a string.</returns>
    public static string GenerateUsings(params string[] additionalUsings)
    {
        var usings = new List<string>
        {
            "using System;",
            "using System.Collections.Generic;",
            "using System.Linq;",
            "using System.Threading.Tasks;"
        };

        if (additionalUsings != null && additionalUsings.Length > 0)
        {
            usings.AddRange(additionalUsings);
        }

        return string.Join(Environment.NewLine, usings.Select(u => u + ";"));
    }

    /// <summary>
    /// Wraps generated code in a namespace declaration.
    /// </summary>
    /// <param name="namespace">The target namespace.</param>
    /// <param name="code">The code to wrap.</param>
    /// <param name="indentLevel">Optional indentation level (default: 0).</param>
    /// <returns>Code wrapped in namespace declaration.</returns>
    public static string WrapInNamespace(string ns, string code, int indentLevel = 0)
    {
        var indent = GetIndent(indentLevel);
        var closeIndent = GetIndent(indentLevel);

        return indent + "namespace " + ns + Environment.NewLine +
               indent + "{" + Environment.NewLine +
               code + Environment.NewLine +
               closeIndent + "}";
    }

    /// <summary>
    /// Wraps generated code in a namespace declaration using GenerationOptions.
    /// </summary>
    /// <param name="options">Generation options controlling namespace style.</param>
    /// <param name="namespace">The target namespace.</param>
    /// <param name="code">The code to wrap.</param>
    /// <param name="indentLevel">Optional indentation level (default: 0).</param>
    /// <returns>Code wrapped in namespace declaration.</returns>
    public static string WrapInNamespace(GenerationOptions options, string ns, string code, int indentLevel = 0)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(ns);

        var indent = GetIndent(indentLevel);
        var namespaceDecl = options.GetNamespaceDeclaration(ns);
        var closingBrace = options.GetNamespaceClosingBrace();

        if (string.IsNullOrEmpty(closingBrace))
        {
            return namespaceDecl + code;
        }

        return namespaceDecl + indent + "{" + Environment.NewLine +
               code + Environment.NewLine +
               indent + closingBrace;
    }

    /// <summary>
    /// Generates a class declaration with optional modifiers, base classes, and documentation.
    /// </summary>
    /// <param name="className">Name of the class.</param>
    /// <param name="modifiers">Access modifiers (e.g., "public sealed").</param>
    /// <param name="baseTypes">Optional base types/interfaces.</param>
    /// <param name="documentation">Optional XML documentation.</param>
    /// <param name="body">Class body content.</param>
    /// <param name="indentLevel">Indentation level.</param>
    /// <returns>Formatted class declaration.</returns>
    public static string GenerateClassDeclaration(
        string className,
        string modifiers = "public sealed",
        string[] baseTypes = null,
        string documentation = null,
        string body = null,
        int indentLevel = 0)
    {
        var indent = GetIndent(indentLevel);
        var lines = new List<string>();

        if (!string.IsNullOrWhiteSpace(documentation))
        {
            lines.Add(indent + "/// <summary>");
            lines.Add(indent + "/// " + documentation);
            lines.Add(indent + "/// </summary>");
        }

        var escapedClassName = EscapeIdentifier(className);
        var declaration = indent + modifiers + " class " + escapedClassName;

        if (baseTypes != null && baseTypes.Length > 0)
        {
            var formattedBaseTypes = baseTypes.Select(FormatTypeName).ToArray();
            declaration += " : " + string.Join(", ", formattedBaseTypes);
        }

        lines.Add(declaration);
        lines.Add(indent + "{");

        if (!string.IsNullOrWhiteSpace(body))
        {
            lines.Add(body);
        }

        lines.Add(indent + "}");

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Generates a method declaration with optional modifiers, parameters, and body.
    /// </summary>
    /// <param name="methodName">Method name.</param>
    /// <param name="returnType">Return type.</param>
    /// <param name="parameters">Method parameters.</param>
    /// <param name="modifiers">Access modifiers.</param>
    /// <param name="documentation">XML documentation.</param>
    /// <param name="body">Method body.</param>
    /// <param name="indentLevel">Indentation level.</param>
    /// <returns>Formatted method declaration.</returns>
    public static string GenerateMethodDeclaration(
        string methodName,
        string returnType,
        string parameters = null,
        string modifiers = "public async",
        string documentation = null,
        string body = null,
        int indentLevel = 1)
    {
        var indent = GetIndent(indentLevel);
        var lines = new List<string>();

        if (!string.IsNullOrWhiteSpace(documentation))
        {
            lines.Add(indent + "/// <summary>");
            lines.Add(indent + "/// " + documentation);
            lines.Add(indent + "/// </summary>");
        }

        var escapedMethodName = EscapeIdentifier(methodName);
        var formattedReturnType = FormatTypeName(returnType);
        var declaration = indent + modifiers + " " + formattedReturnType + " " + escapedMethodName + "(" + parameters + ")";
        lines.Add(declaration);
        lines.Add(indent + "{");

        if (!string.IsNullOrWhiteSpace(body))
        {
            lines.Add(body);
        }

        lines.Add(indent + "}");

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Gets indentation string for the specified level.
    /// </summary>
    /// <param name="level">Indentation level (0 = no indent, 1 = 4 spaces, etc.).</param>
    /// <returns>Indentation string.</returns>
    public static string GetIndent(int level)
    {
        return new string(' ', level * 4);
    }

    /// <summary>
    /// Creates a property declaration.
    /// </summary>
    /// <param name="propertyType">Property type.</param>
    /// <param name="propertyName">Property name.</param>
    /// <param name="accessors">Property accessors (e.g., "get; set;").</param>
    /// <param name="modifiers">Access modifiers.</param>
    /// <param name="documentation">XML documentation.</param>
    /// <param name="indentLevel">Indentation level.</param>
    /// <returns>Formatted property declaration.</returns>
    public static string GeneratePropertyDeclaration(
        string propertyType,
        string propertyName,
        string accessors = "get; set;",
        string modifiers = "",
        string documentation = null,
        int indentLevel = 1)
    {
        var indent = GetIndent(indentLevel);
        var lines = new List<string>();

        if (!string.IsNullOrWhiteSpace(documentation))
        {
            lines.Add(indent + "/// <summary>");
            lines.Add(indent + "/// " + documentation);
            lines.Add(indent + "/// </summary>");
        }

        var escapedPropertyName = EscapeIdentifier(propertyName);
        var formattedPropertyType = FormatTypeName(propertyType);
        var declaration = indent + modifiers + " " + formattedPropertyType + " " + escapedPropertyName + " { " + accessors + " }";
        lines.Add(declaration);

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Creates a field declaration.
    /// </summary>
    /// <param name="fieldType">Field type.</param>
    /// <param name="fieldName">Field name.</param>
    /// <param name="initializer">Optional initializer.</param>
    /// <param name="modifiers">Access modifiers.</param>
    /// <param name="indentLevel">Indentation level.</param>
    /// <returns>Formatted field declaration.</returns>
    public static string GenerateFieldDeclaration(
        string fieldType,
        string fieldName,
        string initializer = null,
        string modifiers = "private readonly",
        int indentLevel = 1)
    {
        var indent = GetIndent(indentLevel);
        var escapedFieldName = EscapeIdentifier(fieldName);
        var formattedFieldType = FormatTypeName(fieldType);
        var declaration = indent + modifiers + " " + formattedFieldType + " " + escapedFieldName;

        if (!string.IsNullOrWhiteSpace(initializer))
        {
            declaration += " = " + initializer + ";";
        }
        else
        {
            declaration += ";";
        }

        return declaration;
    }

    /// <summary>
    /// Creates a variable declaration.
    /// </summary>
    /// <param name="variableType">Variable type.</param>
    /// <param name="variableName">Variable name.</param>
    /// <param name="initializer">Initializer expression.</param>
    /// <param name="indentLevel">Indentation level.</param>
    /// <returns>Formatted variable declaration.</returns>
    public static string GenerateVariableDeclaration(
        string variableType,
        string variableName,
        string initializer,
        int indentLevel = 1)
    {
        var indent = GetIndent(indentLevel);
        var escapedVariableName = EscapeIdentifier(variableName);
        var formattedVariableType = FormatTypeName(variableType);
        return indent + formattedVariableType + " " + escapedVariableName + " = " + initializer + ";";
    }

    /// <summary>
    /// Creates a comment block.
    /// </summary>
    /// <param name="commentText">Comment text.</param>
    /// <param name="indentLevel">Indentation level.</param>
    /// <returns>Formatted comment block.</returns>
    public static string GenerateComment(string commentText, int indentLevel = 0)
    {
        var indent = GetIndent(indentLevel);
        return indent + "// " + commentText;
    }

    /// <summary>
    /// Creates a multi-line string literal with proper indentation.
    /// </summary>
    /// <param name="content">Content lines.</param>
    /// <param name="indentLevel">Indentation level.</param>
    /// <returns>Formatted multi-line string.</returns>
    public static string GenerateMultilineString(IEnumerable<string> content, int indentLevel = 0)
    {
        var indent = GetIndent(indentLevel);
        return string.Join(Environment.NewLine, content.Select(line => indent + line));
    }

    /// <summary>
    /// Escapes a C# identifier if it's a keyword or contains invalid characters.
    /// </summary>
    /// <param name="identifier">The identifier to escape.</param>
    /// <returns>The escaped identifier, prefixed with '@' if needed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when identifier is null.</exception>
    public static string EscapeIdentifier(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);

        var keywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
            "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum",
            "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto",
            "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace",
            "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
            "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
            "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked",
            "unsafe", "ushort", "using", "virtual", "void", "volatile", "while"
        };

        if (keywords.Contains(identifier))
        {
            return "@" + identifier;
        }

        if (identifier.Length > 0 && char.IsDigit(identifier[0]))
        {
            return "@" + identifier;
        }

        if (identifier.Length == 0 ||
            (!char.IsLetter(identifier[0]) && identifier[0] != '_'))
        {
            return "@" + identifier;
        }

        foreach (var c in identifier)
        {
            if (!char.IsLetterOrDigit(c) && c != '_')
            {
                return "@" + identifier;
            }
        }

        return identifier;
    }

    /// <summary>
    /// Formats a type name using Roslyn's SymbolDisplayFormat for proper
    /// handling of generics, nested types, and global namespace types.
    /// </summary>
    /// <param name="typeName">The type name to format.</param>
    /// <returns>Properly formatted type name.</returns>
    /// <exception cref="ArgumentNullException">Thrown when typeName is null.</exception>
    public static string FormatTypeName(string typeName)
    {
        ArgumentNullException.ThrowIfNull(typeName);

        var normalizedType = typeName.Trim();

        var typeAliasMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "int", "int" },
            { "long", "long" },
            { "decimal", "decimal" },
            { "double", "double" },
            { "float", "float" },
            { "bool", "bool" },
            { "string", "string" },
            { "object", "object" },
            { "void", "void" },
            { "byte", "byte" },
            { "sbyte", "sbyte" },
            { "short", "short" },
            { "ushort", "ushort" },
            { "uint", "uint" },
            { "ulong", "ulong" },
            { "char", "char" },
            { "nint", "nint" },
            { "nuint", "nuint" }
        };

        if (typeAliasMap.TryGetValue(normalizedType, out var fullName))
        {
            return fullName;
        }

        try
        {
            var typeSyntax = SyntaxFactory.ParseTypeName(normalizedType);
            var formattedTypeName = typeSyntax.ToFullString();
            return CleanRoslynFormattedTypeName(formattedTypeName);
        }
        catch
        {
            return FormatTypeNameFallback(normalizedType);
        }
    }

    /// <summary>
    /// Fallback method for formatting type names when Roslyn parsing fails.
    /// </summary>
    /// <param name="typeName">The type name to format.</param>
    /// <returns>Properly formatted type name.</returns>
    private static string FormatTypeNameFallback(string typeName)
    {
        var normalizedType = typeName.Trim();

        if (normalizedType.Contains('`'))
        {
            var parts = normalizedType.Split('`');
            if (parts.Length == 2 && int.TryParse(parts[1], out var arity))
            {
                var genericParams = string.Join(", ", Enumerable.Range(1, arity).Select(i => $"T{i}"));
                return parts[0] + "<" + genericParams + ">";
            }
        }

        if (normalizedType.Contains('+'))
        {
            return normalizedType.Replace('+', '.');
        }

        if (normalizedType.StartsWith("::", StringComparison.Ordinal))
        {
            return "global" + normalizedType;
        }

        return normalizedType;
    }

    /// <summary>
    /// Cleans up type names formatted by Roslyn's ToFullString() method.
    /// </summary>
    /// <param name="formattedTypeName">The type name formatted by Roslyn.</param>
    /// <returns>Cleaned up type name.</returns>
    private static string CleanRoslynFormattedTypeName(string formattedTypeName)
    {
        var cleaned = formattedTypeName
            .Replace("  ", " ")
            .Trim();

        if (cleaned.EndsWith(";", StringComparison.Ordinal))
        {
            cleaned = cleaned.Substring(0, cleaned.Length - 1).Trim();
        }

        return cleaned;
    }

    /// <summary>
    /// Formats a type name with proper escaping for use as an identifier.
    /// </summary>
    /// <param name="typeName">The type name to format.</param>
    /// <returns>Properly formatted and escaped type name.</returns>
    public static string FormatTypeNameForIdentifier(string typeName)
    {
        ArgumentNullException.ThrowIfNull(typeName);
        var formatted = FormatTypeName(typeName);
        return EscapeIdentifier(formatted);
    }

    /// <summary>
    /// Escapes all identifiers in a type name string.
    /// </summary>
    /// <param name="typeName">The type name to process.</param>
    /// <returns>Type name with identifiers properly escaped.</returns>
    public static string EscapeTypeNameIdentifiers(string typeName)
    {
        ArgumentNullException.ThrowIfNull(typeName);

        var result = typeName;
        var openBracket = result.IndexOf('<');
        var closeBracket = result.LastIndexOf('>');

        if (openBracket >= 0 && closeBracket > openBracket)
        {
            var genericPart = result.Substring(openBracket + 1, closeBracket - openBracket - 1);
            var parts = genericPart.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i].Trim();
                parts[i] = EscapeIdentifier(part);
            }

            var innerGeneric = string.Join(", ", parts);
            result = result.Substring(0, openBracket + 1) + innerGeneric + result.Substring(closeBracket);
        }

        return result;
    }

    /// <summary>
    /// Generates a complete source file with all generation options applied.
    /// </summary>
    /// <param name="options">Generation options controlling file format.</param>
    /// <param name="namespace">The target namespace.</param>
    /// <param name="code">The main code content.</param>
    /// <param name="additionalUsings">Additional using directives.</param>
    /// <param name="author">Author information.</param>
    /// <param name="description">File description.</param>
    /// <param name="generatorName">Name of the generator producing the code.</param>
    /// <param name="generatorVersion">Version of the generator.</param>
    /// <returns>Complete formatted source file.</returns>
    public static string GenerateSourceFile(
        GenerationOptions options,
        string @namespace,
        string code,
        string[] additionalUsings = null,
        string author = "Vladyslav Zaiets | https://sarmkadan.com",
        string description = null,
        string generatorName = "DotNetSourceGeneratorToolkit",
        string generatorVersion = "1.0.0")
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(@namespace);

        var builder = new CodeEmitterBuilder()
            .WithOptions(options)
            .WithNamespace(@namespace)
            .WithUsings(additionalUsings ?? Array.Empty<string>())
            .WithHeader(author, description)
            .WithGenerator(generatorName, generatorVersion);

        if (!string.IsNullOrEmpty(code))
        {
            builder.WithMember(code);
        }

        return builder.Build().Emit();
    }
}
