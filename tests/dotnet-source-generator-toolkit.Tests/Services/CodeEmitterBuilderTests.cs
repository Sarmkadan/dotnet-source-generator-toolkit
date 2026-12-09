#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System;
using System.Linq;
using DotNetSourceGeneratorToolkit.Domain;
using DotNetSourceGeneratorToolkit.Services;
using FluentAssertions;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace DotNetSourceGeneratorToolkit.Tests.Services;

/// <summary>
/// Contains unit tests for <see cref="CodeEmitterBuilder"/> and for the
/// <see cref="CodeEmitter.GenerateSourceFile"/> path that now runs through it.
/// </summary>
public sealed class CodeEmitterBuilderTests
{
    // ---------------------------------------------------------------------
    // Defaults
    // ---------------------------------------------------------------------

    /// <summary>
    /// Tests that a builder with only a namespace produces the documented defaults:
    /// nullable enabled, standard usings, braced namespace, and [GeneratedCode] emitted.
    /// </summary>
    [Fact]
    public void Build_WithOnlyNamespace_AppliesDocumentedDefaults()
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns");

        // Act
        var output = builder.Build().Emit();

        // Assert
        output.Should().Contain("#nullable enable");
        output.Should().Contain("using System;");
        output.Should().Contain("using System.Collections.Generic;");
        output.Should().Contain("using System.Linq;");
        output.Should().Contain("using System.Threading.Tasks;");
        output.Should().Contain("namespace My.Ns" + Environment.NewLine + "{");
        output.Should().NotContain("// =====", "no header is emitted unless a HeaderComment is configured");
        output.Should().NotContain("GeneratedCode", "the attribute needs a declaration to attach to");
    }

    /// <summary>
    /// Tests that the default usings list matches the four standard System namespaces, in order.
    /// </summary>
    [Fact]
    public void StandardUsings_ContainsFourSystemNamespacesInOrder()
    {
        // Arrange & Act
        var usings = CodeEmitterBuilder.StandardUsings;

        // Assert
        usings.Should().Equal("System", "System.Collections.Generic", "System.Linq", "System.Threading.Tasks");
    }

    /// <summary>
    /// Tests that the default indentation is four spaces per level inside a braced namespace.
    /// </summary>
    [Fact]
    public void Build_WithClassAndMember_UsesFourSpaceIndentByDefault()
    {
        // Arrange
        var builder = new CodeEmitterBuilder()
            .WithNamespace("My.Ns")
            .WithClass("Foo")
            .WithMember("public int X { get; set; }");

        // Act
        var output = builder.Build().Emit();

        // Assert
        output.Should().Contain(Environment.NewLine + "    public sealed class Foo");
        output.Should().Contain(Environment.NewLine + "        public int X { get; set; }");
        output.Should().Contain(
            "    [global::System.CodeDom.Compiler.GeneratedCode(\"DotNetSourceGeneratorToolkit\", \"1.0.0\")]" +
            Environment.NewLine + "    public sealed class Foo",
            "the [GeneratedCode] attribute is emitted directly on the class");
    }

    /// <summary>
    /// Tests that the default class modifiers are "public sealed".
    /// </summary>
    [Fact]
    public void WithClass_WithoutModifiers_DefaultsToPublicSealed()
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns").WithClass("Foo");

        // Act
        var output = builder.Build().Emit();

        // Assert
        output.Should().Contain("public sealed class Foo");
    }

    /// <summary>
    /// Tests that WithoutDefaultUsings removes the standard usings and leaves explicitly added ones.
    /// </summary>
    [Fact]
    public void WithoutDefaultUsings_RemovesStandardUsingsOnly()
    {
        // Arrange
        var builder = new CodeEmitterBuilder()
            .WithNamespace("My.Ns")
            .WithUsing("System.Text")
            .WithoutDefaultUsings();

        // Act
        var output = builder.Build().Emit();

        // Assert
        output.Should().Contain("using System.Text;");
        output.Should().NotContain("using System;");
        output.Should().NotContain("using System.Linq;");
    }

    /// <summary>
    /// Tests that adding a using that is already present does not emit it twice.
    /// </summary>
    [Fact]
    public void WithUsing_DuplicateOfDefault_EmitsOnce()
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns").WithUsing("System");

        // Act
        var output = builder.Build().Emit();

        // Assert
        output.Split(Environment.NewLine).Count(line => line == "using System;").Should().Be(1);
    }

    /// <summary>
    /// Tests that emitted usings use the "using X;" form, with no doubled semicolon.
    /// </summary>
    [Fact]
    public void Emit_UsingLines_UseSingleSemicolon()
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns").WithUsing("System.Text");

        // Act
        var output = builder.Build().Emit();

        // Assert
        output.Should().Contain("using System.Text;");
        output.Should().NotContain(";;");
    }

    // ---------------------------------------------------------------------
    // Cross-field requirements
    // ---------------------------------------------------------------------

    /// <summary>
    /// Tests that Build fails when no namespace has been set.
    /// </summary>
    [Fact]
    public void Build_WithoutNamespace_ThrowsInvalidOperationException()
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithClass("Foo");

        // Act
        var act = () => builder.Build();

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*namespace*");
    }

    /// <summary>
    /// Tests that class-only settings are rejected before WithClass is called.
    /// </summary>
    [Fact]
    public void WithBaseType_BeforeWithClass_ThrowsInvalidOperationException()
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns");

        // Act
        var act = () => builder.WithBaseType("IDisposable");

        // Assert
        act.Should().Throw<InvalidOperationException>();
    }

    /// <summary>
    /// Tests that a documentation summary is rejected before WithClass is called.
    /// </summary>
    [Fact]
    public void WithDocumentation_BeforeWithClass_ThrowsInvalidOperationException()
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns");

        // Act
        var act = () => builder.WithDocumentation("Summary");

        // Assert
        act.Should().Throw<InvalidOperationException>();
    }

    /// <summary>
    /// Tests that a builder can be reused, and that an emitter keeps the state it was built with.
    /// </summary>
    [Fact]
    public void Build_AfterFurtherChanges_DoesNotAffectEarlierEmitter()
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns").WithClass("First");
        var first = builder.Build();

        // Act
        builder.WithClass("Second").WithMember("public int X;");
        var firstOutput = first.Emit();
        var secondOutput = builder.Build().Emit();

        // Assert
        firstOutput.Should().Contain("class First");
        firstOutput.Should().NotContain("Second");
        secondOutput.Should().Contain("class Second");
    }

    // ---------------------------------------------------------------------
    // Validation
    // ---------------------------------------------------------------------

    /// <summary>
    /// Tests that a null namespace throws ArgumentNullException.
    /// </summary>
    [Fact]
    public void WithNamespace_Null_ThrowsArgumentNullException()
    {
        // Arrange
        var builder = new CodeEmitterBuilder();

        // Act
        var act = () => builder.WithNamespace(null!);

        // Assert
        act.Should().Throw<ArgumentNullException>();
    }

    /// <summary>
    /// Tests that empty, whitespace, and malformed namespaces are rejected.
    /// </summary>
    /// <param name="value">An invalid namespace.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("My..Ns")]
    [InlineData("1My.Ns")]
    [InlineData("My.class")]
    [InlineData("My Ns")]
    public void WithNamespace_InvalidValue_ThrowsArgumentException(string value)
    {
        // Arrange
        var builder = new CodeEmitterBuilder();

        // Act
        var act = () => builder.WithNamespace(value);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    /// <summary>
    /// Tests that a valid dotted namespace is accepted, with surrounding whitespace trimmed.
    /// </summary>
    [Fact]
    public void WithNamespace_DottedValueWithWhitespace_IsAcceptedAndTrimmed()
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("  My.Ns.Deep  ");

        // Act
        var output = builder.Build().Emit();

        // Assert
        output.Should().Contain("namespace My.Ns.Deep");
    }

    /// <summary>
    /// Tests that malformed using directives are rejected.
    /// </summary>
    /// <param name="value">An invalid using target.</param>
    [Theory]
    [InlineData("")]
    [InlineData("System;")]
    [InlineData("using System")]
    [InlineData("System Text")]
    [InlineData("System..Text")]
    public void WithUsing_InvalidValue_ThrowsArgumentException(string value)
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns");

        // Act
        var act = () => builder.WithUsing(value);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    /// <summary>
    /// Tests that WithUsings rejects a null collection.
    /// </summary>
    [Fact]
    public void WithUsings_NullArray_ThrowsArgumentNullException()
    {
        // Arrange
        var builder = new CodeEmitterBuilder();

        // Act
        var act = () => builder.WithUsings(null!);

        // Assert
        act.Should().Throw<ArgumentNullException>();
    }

    /// <summary>
    /// Tests that an indent size below 1 is rejected.
    /// </summary>
    /// <param name="size">An invalid indent size.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public void WithIndentSize_BelowOne_ThrowsArgumentOutOfRangeException(int size)
    {
        // Arrange
        var builder = new CodeEmitterBuilder();

        // Act
        var act = () => builder.WithIndentSize(size);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>
    /// Tests that an undefined nullable context value is rejected.
    /// </summary>
    [Fact]
    public void WithNullableContext_UndefinedValue_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var builder = new CodeEmitterBuilder();

        // Act
        var act = () => builder.WithNullableContext((NullableContext)99);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>
    /// Tests that an undefined namespace style value is rejected.
    /// </summary>
    [Fact]
    public void WithNamespaceStyle_UndefinedValue_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var builder = new CodeEmitterBuilder();

        // Act
        var act = () => builder.WithNamespaceStyle((NamespaceStyle)99);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>
    /// Tests that WithOptions rejects null and options that fail validation.
    /// </summary>
    [Fact]
    public void WithOptions_NullOrInvalid_Throws()
    {
        // Arrange
        var builder = new CodeEmitterBuilder();

        // Act & Assert
        var nullAct = () => builder.WithOptions(null!);
        nullAct.Should().Throw<ArgumentNullException>();

        var invalidAct = () => builder.WithOptions(new GenerationOptions { IndentSize = 0 });
        invalidAct.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>
    /// Tests that class names which are keywords or invalid identifiers are rejected.
    /// </summary>
    /// <param name="name">An invalid class name.</param>
    [Theory]
    [InlineData("class")]
    [InlineData("1Foo")]
    [InlineData("My Class")]
    [InlineData("")]
    public void WithClass_InvalidName_ThrowsArgumentException(string name)
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns");

        // Act
        var act = () => builder.WithClass(name);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    /// <summary>
    /// Tests that unknown, empty, and repeated class modifiers are rejected.
    /// </summary>
    /// <param name="modifiers">An invalid modifier list.</param>
    [Theory]
    [InlineData("")]
    [InlineData("publicc sealed")]
    [InlineData("public public")]
    [InlineData("public async")]
    public void WithClass_InvalidModifiers_ThrowsArgumentException(string modifiers)
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns");

        // Act
        var act = () => builder.WithClass("Foo", modifiers);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    /// <summary>
    /// Tests that a multi-line documentation summary is rejected.
    /// </summary>
    [Fact]
    public void WithDocumentation_MultiLine_ThrowsArgumentException()
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns").WithClass("Foo");

        // Act
        var act = () => builder.WithDocumentation("first" + Environment.NewLine + "second");

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    /// <summary>
    /// Tests that null or empty member code is rejected.
    /// </summary>
    /// <param name="code">Invalid member text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void WithMember_NullOrEmpty_Throws(string? code)
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns");

        // Act
        var act = () => builder.WithMember(code!);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    // ---------------------------------------------------------------------
    // Output shape
    // ---------------------------------------------------------------------

    /// <summary>
    /// Tests that each nullable context emits the matching directive, or none.
    /// </summary>
    /// <param name="context">The nullable context.</param>
    /// <param name="expectedDirective">The directive expected in the output, or null.</param>
    [Theory]
    [InlineData(NullableContext.Enable, "#nullable enable")]
    [InlineData(NullableContext.Disable, "#nullable disable")]
    [InlineData(NullableContext.None, null)]
    public void WithNullableContext_EmitsMatchingDirective(NullableContext context, string? expectedDirective)
    {
        // Arrange
        var builder = new CodeEmitterBuilder().WithNamespace("My.Ns").WithNullableContext(context);

        // Act
        var output = builder.Build().Emit();

        // Assert
        if (expectedDirective is null)
        {
            output.Should().NotContain("#nullable");
        }
        else
        {
            output.Should().Contain(expectedDirective);
        }
    }

    /// <summary>
    /// Tests that file-scoped namespaces are emitted without braces and parse cleanly.
    /// </summary>
    [Fact]
    public void WithNamespaceStyle_FileScoped_EmitsSemicolonNamespaceAndNoBraces()
    {
        // Arrange
        var builder = new CodeEmitterBuilder()
            .WithNamespace("My.Ns")
            .WithNamespaceStyle(NamespaceStyle.FileScoped)
            .WithClass("Foo")
            .WithMember("public int X;");

        // Act
        var output = builder.Build().Emit();

        // Assert
        output.Should().Contain("namespace My.Ns;");
        output.Should().NotContain("namespace My.Ns" + Environment.NewLine + "{");
        output.Should().Contain(Environment.NewLine + "public sealed class Foo");
        output.Should().Contain(Environment.NewLine + "    public int X;");
        ParseErrors(output).Should().BeEmpty();
    }

    /// <summary>
    /// Tests that the indent size controls the indentation of the class and its members.
    /// </summary>
    [Fact]
    public void WithIndentSize_TwoSpaces_ControlsClassAndMemberIndentation()
    {
        // Arrange
        var builder = new CodeEmitterBuilder()
            .WithNamespace("My.Ns")
            .WithIndentSize(2)
            .WithClass("Foo")
            .WithMember("public int X;");

        // Act
        var output = builder.Build().Emit();

        // Assert
        output.Should().Contain(Environment.NewLine + "  public sealed class Foo");
        output.Should().Contain(Environment.NewLine + "    public int X;");
    }

    /// <summary>
    /// Tests that a full class with modifiers, base types, documentation and members emits valid C#.
    /// </summary>
    [Fact]
    public void Build_FullClassConfiguration_EmitsParseableCode()
    {
        // Arrange
        var builder = new CodeEmitterBuilder()
            .WithNamespace("My.Ns")
            .WithUsing("System.Text")
            .WithClass("Foo", "public sealed partial")
            .WithBaseType("IDisposable")
            .WithBaseType("IEquatable<Foo>")
            .WithDocumentation("Summary text.")
            .WithMember("public void Dispose() { }")
            .WithMember("public bool Equals(Foo? other) => other is not null;");

        // Act
        var output = builder.Build().Emit();

        // Assert
        output.Should().Contain("/// <summary>");
        output.Should().Contain("/// Summary text.");
        output.Should().Contain("public sealed partial class Foo : IDisposable, IEquatable<Foo>");
        ParseErrors(output).Should().BeEmpty();
    }

    /// <summary>
    /// Tests that raw members without a class are emitted verbatim and parse cleanly.
    /// </summary>
    [Fact]
    public void Build_RawMembersWithoutClass_EmitsVerbatimInNamespace()
    {
        // Arrange
        var builder = new CodeEmitterBuilder()
            .WithNamespace("My.Ns")
            .WithMember("public enum Color { Red }");

        // Act
        var output = builder.Build().Emit();

        // Assert
        output.Should().Contain(Environment.NewLine + "public enum Color { Red }" + Environment.NewLine + "}");
        ParseErrors(output).Should().BeEmpty();
    }

    // ---------------------------------------------------------------------
    // GenerateSourceFile (migrated to the builder)
    // ---------------------------------------------------------------------

    /// <summary>
    /// Tests that GenerateSourceFile with default options produces parseable C# with one namespace brace pair.
    /// This guards against the duplicated opening brace the previous implementation emitted.
    /// </summary>
    [Fact]
    public void GenerateSourceFile_DefaultOptions_ProducesParseableCode()
    {
        // Arrange
        const string body = "public sealed class Foo\n{\n}";

        // Act
        var output = CodeEmitter.GenerateSourceFile(GenerationOptions.Default, "My.Ns", body);

        // Assert
        output.Split(Environment.NewLine).Count(line => line.Trim() == "{").Should().Be(2,
            "one brace for the namespace and one for the class body");
        ParseErrors(output).Should().BeEmpty();
    }

    /// <summary>
    /// Tests that additional usings passed to GenerateSourceFile keep the using keyword and a single semicolon.
    /// </summary>
    [Fact]
    public void GenerateSourceFile_AdditionalUsing_EmitsUsingKeyword()
    {
        // Arrange
        var additional = new[] { "System.Text" };

        // Act
        var output = CodeEmitter.GenerateSourceFile(GenerationOptions.Default, "My.Ns", "", additional);

        // Assert
        output.Should().Contain("using System.Text;");
        output.Should().NotContain(";;");
    }

    /// <summary>
    /// Tests that GenerateSourceFile with file-scoped namespaces produces parseable C#.
    /// </summary>
    [Fact]
    public void GenerateSourceFile_FileScoped_ProducesParseableCode()
    {
        // Arrange
        const string body = "public sealed class Foo\n{\n}";

        // Act
        var output = CodeEmitter.GenerateSourceFile(GenerationOptions.FileScoped, "My.Ns", body);

        // Assert
        output.Should().Contain("namespace My.Ns;");
        ParseErrors(output).Should().BeEmpty();
    }

    /// <summary>
    /// Tests that GenerateSourceFile keeps its argument validation.
    /// </summary>
    [Fact]
    public void GenerateSourceFile_NullOptionsOrEmptyNamespace_Throws()
    {
        // Act & Assert
        var nullOptions = () => CodeEmitter.GenerateSourceFile(null!, "My.Ns", "");
        nullOptions.Should().Throw<ArgumentNullException>();

        var emptyNamespace = () => CodeEmitter.GenerateSourceFile(GenerationOptions.Default, "", "");
        emptyNamespace.Should().Throw<ArgumentException>();
    }

    private static System.Collections.Generic.List<Microsoft.CodeAnalysis.Diagnostic> ParseErrors(string code)
    {
        return CSharpSyntaxTree.ParseText(code)
            .GetDiagnostics()
            .Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
            .ToList();
    }
}
