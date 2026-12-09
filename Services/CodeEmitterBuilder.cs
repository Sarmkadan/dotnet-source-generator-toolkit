#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using DotNetSourceGeneratorToolkit.Domain;

namespace DotNetSourceGeneratorToolkit.Services;

/// <summary>
/// Fluent builder that assembles a validated <see cref="CodeEmitter"/>.
/// </summary>
/// <remarks>
/// Defaults: <see cref="GenerationOptions.Default"/> (nullable enabled, braced namespace,
/// 4-space indent, [GeneratedCode] emitted), the standard System usings, no class wrapper,
/// and no header comment. Each setter validates its input immediately, so an invalid value
/// fails at the call that introduced it. <see cref="Build"/> checks the remaining cross-field
/// requirements (a namespace must be set).
/// </remarks>
internal sealed class CodeEmitterBuilder
{
    /// <summary>Usings added by default, in emission order.</summary>
    public static IReadOnlyList<string> StandardUsings { get; } =
        new[] { "System", "System.Collections.Generic", "System.Linq", "System.Threading.Tasks" };

    /// <summary>Modifiers accepted on a class declaration.</summary>
    private static readonly HashSet<string> AllowedClassModifiers = new(StringComparer.Ordinal)
    {
        "public", "internal", "private", "protected", "sealed", "static", "partial", "abstract", "file"
    };

    private const string DefaultAuthor = "Vladyslav Zaiets | https://sarmkadan.com";
    private const string DefaultClassModifiers = "public sealed";
    private const string DefaultGeneratorName = "DotNetSourceGeneratorToolkit";
    private const string DefaultGeneratorVersion = "1.0.0";

    private readonly List<string> _usings = new(StandardUsings);
    private readonly List<string> _members = new();
    private readonly List<string> _baseTypes = new();

    private GenerationOptions _options = GenerationOptions.Default;
    private string? _namespace;
    private string? _className;
    private string _classModifiers = DefaultClassModifiers;
    private string? _documentation;
    private string _author = DefaultAuthor;
    private string? _description;
    private string _generatorName = DefaultGeneratorName;
    private string _generatorVersion = DefaultGeneratorVersion;

    /// <summary>
    /// Sets the target namespace. Required before <see cref="Build"/>.
    /// </summary>
    /// <param name="namespace">A dot-separated namespace whose segments are valid C# identifiers.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="namespace"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the value is empty or not a valid qualified name.</exception>
    public CodeEmitterBuilder WithNamespace(string @namespace)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(@namespace);
        var normalized = @namespace.Trim();
        ValidateQualifiedName(normalized, nameof(@namespace));
        _namespace = normalized;
        return this;
    }

    /// <summary>
    /// Adds a using directive. Duplicates are ignored.
    /// </summary>
    /// <param name="namespace">The namespace to import, e.g. "System.Text".</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="namespace"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the value is not a valid qualified name.</exception>
    public CodeEmitterBuilder WithUsing(string @namespace)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(@namespace);
        var normalized = @namespace.Trim();
        ValidateQualifiedName(normalized, nameof(@namespace));

        if (!_usings.Contains(normalized, StringComparer.Ordinal))
        {
            _usings.Add(normalized);
        }

        return this;
    }

    /// <summary>
    /// Adds several using directives, in order. See <see cref="WithUsing"/>.
    /// </summary>
    /// <param name="namespaces">The namespaces to import.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the collection or any element is null.</exception>
    /// <exception cref="ArgumentException">Thrown when any element is not a valid qualified name.</exception>
    public CodeEmitterBuilder WithUsings(params string[] namespaces)
    {
        ArgumentNullException.ThrowIfNull(namespaces);

        foreach (var ns in namespaces)
        {
            WithUsing(ns);
        }

        return this;
    }

    /// <summary>
    /// Removes the standard System usings that are added by default.
    /// </summary>
    /// <returns>This builder.</returns>
    public CodeEmitterBuilder WithoutDefaultUsings()
    {
        _usings.RemoveAll(u => StandardUsings.Contains(u, StringComparer.Ordinal));
        return this;
    }

    /// <summary>
    /// Sets the nullable context directive.
    /// </summary>
    /// <param name="context">The nullable context.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="context"/> is not a defined value.</exception>
    public CodeEmitterBuilder WithNullableContext(NullableContext context)
    {
        if (!Enum.IsDefined(context))
        {
            throw new ArgumentOutOfRangeException(nameof(context), context, "Unknown nullable context.");
        }

        _options = _options with { NullableContext = context };
        return this;
    }

    /// <summary>
    /// Sets the namespace declaration style (braced or file-scoped).
    /// </summary>
    /// <param name="style">The namespace style.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="style"/> is not a defined value.</exception>
    public CodeEmitterBuilder WithNamespaceStyle(NamespaceStyle style)
    {
        if (!Enum.IsDefined(style))
        {
            throw new ArgumentOutOfRangeException(nameof(style), style, "Unknown namespace style.");
        }

        _options = _options with { NamespaceStyle = style };
        return this;
    }

    /// <summary>
    /// Sets the number of spaces per indentation level.
    /// </summary>
    /// <param name="size">Spaces per level; must be at least 1.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="size"/> is less than 1.</exception>
    public CodeEmitterBuilder WithIndentSize(int size)
    {
        if (size < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "Indent size must be at least 1.");
        }

        _options = _options with { IndentSize = size };
        return this;
    }

    /// <summary>
    /// Replaces the nullable, namespace, indentation, header and attribute settings with a complete
    /// <see cref="GenerationOptions"/> instance.
    /// </summary>
    /// <param name="options">The options to apply.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the options fail <see cref="GenerationOptions.Validate"/>.</exception>
    public CodeEmitterBuilder WithOptions(GenerationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _options = options;
        return this;
    }

    /// <summary>
    /// Sets the author and optional description used by the header comment.
    /// The header is only emitted when the options carry a <see cref="GenerationOptions.HeaderComment"/>.
    /// </summary>
    /// <param name="author">The author text.</param>
    /// <param name="description">Optional file description.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="author"/> is null or whitespace.</exception>
    public CodeEmitterBuilder WithHeader(string author, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(author);
        _author = author;
        _description = string.IsNullOrWhiteSpace(description) ? null : description;
        return this;
    }

    /// <summary>
    /// Sets the generator name and version used by the [GeneratedCode] attribute.
    /// </summary>
    /// <param name="name">Generator name.</param>
    /// <param name="version">Generator version.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public CodeEmitterBuilder WithGenerator(string name, string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        _generatorName = name;
        _generatorVersion = version;
        return this;
    }

    /// <summary>
    /// Wraps the members in a class declaration. Without this call, members are emitted
    /// directly into the namespace as raw code.
    /// </summary>
    /// <param name="name">Class name; must be a valid, non-keyword C# identifier.</param>
    /// <param name="modifiers">Space-separated modifiers from: public, internal, private, protected, sealed, static, partial, abstract, file.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the name or a modifier is invalid, or a modifier repeats.</exception>
    public CodeEmitterBuilder WithClass(string name, string modifiers = DefaultClassModifiers)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var trimmed = name.Trim();
        if (CodeEmitter.EscapeIdentifier(trimmed) != trimmed)
        {
            throw new ArgumentException($"'{trimmed}' is not a valid C# identifier.", nameof(name));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(modifiers);
        var tokens = modifiers.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            throw new ArgumentException("At least one class modifier is required.", nameof(modifiers));
        }

        if (tokens.Distinct(StringComparer.Ordinal).Count() != tokens.Length)
        {
            throw new ArgumentException($"Duplicate class modifier in '{modifiers}'.", nameof(modifiers));
        }

        foreach (var token in tokens)
        {
            if (!AllowedClassModifiers.Contains(token))
            {
                throw new ArgumentException($"'{token}' is not an allowed class modifier.", nameof(modifiers));
            }
        }

        _className = trimmed;
        _classModifiers = string.Join(" ", tokens);
        return this;
    }

    /// <summary>
    /// Adds a base type or interface to the class. Requires <see cref="WithClass"/>.
    /// </summary>
    /// <param name="type">The base type, e.g. "IDisposable".</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no class has been configured.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="type"/> is empty.</exception>
    public CodeEmitterBuilder WithBaseType(string type)
    {
        RequireClass(nameof(WithBaseType));
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        _baseTypes.Add(type.Trim());
        return this;
    }

    /// <summary>
    /// Sets a single-line XML summary on the class. Requires <see cref="WithClass"/>.
    /// Passing null or whitespace clears it.
    /// </summary>
    /// <param name="summary">The summary text; must not contain line breaks.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no class has been configured.</exception>
    /// <exception cref="ArgumentException">Thrown when the summary spans multiple lines.</exception>
    public CodeEmitterBuilder WithDocumentation(string? summary)
    {
        RequireClass(nameof(WithDocumentation));

        if (string.IsNullOrWhiteSpace(summary))
        {
            _documentation = null;
            return this;
        }

        if (summary.IndexOfAny(new[] { '\r', '\n' }) >= 0)
        {
            throw new ArgumentException("Documentation summary must be a single line.", nameof(summary));
        }

        _documentation = summary.Trim();
        return this;
    }

    /// <summary>
    /// Adds a member or raw code snippet. Snippets are emitted in the order added.
    /// Inside a class each line is indented one level; without a class the text is emitted verbatim.
    /// </summary>
    /// <param name="code">The code to add, without leading indentation.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="code"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="code"/> is empty.</exception>
    public CodeEmitterBuilder WithMember(string code)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        _members.Add(code);
        return this;
    }

    /// <summary>
    /// Validates the cross-field configuration and creates the emitter.
    /// The builder can be reused afterwards; the emitter takes a snapshot of its state.
    /// </summary>
    /// <returns>A configured <see cref="CodeEmitter"/>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no namespace has been set.</exception>
    public CodeEmitter Build()
    {
        if (_namespace is null)
        {
            throw new InvalidOperationException("A namespace is required. Call WithNamespace before Build().");
        }

        CodeEmitter.ClassSettings? cls = _className is null
            ? null
            : new CodeEmitter.ClassSettings(_className, _classModifiers, _baseTypes.ToArray(), _documentation);

        return new CodeEmitter(new CodeEmitter.Settings(
            Namespace: _namespace,
            Usings: _usings.ToArray(),
            Options: _options,
            Class: cls,
            Members: _members.ToArray(),
            Author: _author,
            Description: _description,
            GeneratorName: _generatorName,
            GeneratorVersion: _generatorVersion));
    }

    private void RequireClass(string callerName)
    {
        if (_className is null)
        {
            throw new InvalidOperationException($"{callerName} requires a class. Call WithClass first.");
        }
    }

    private static void ValidateQualifiedName(string value, string paramName)
    {
        foreach (var segment in value.Split('.'))
        {
            if (CodeEmitter.EscapeIdentifier(segment) != segment)
            {
                throw new ArgumentException($"'{value}' is not a valid qualified name.", paramName);
            }
        }
    }
}
