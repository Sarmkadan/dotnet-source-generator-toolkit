#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using DotNetSourceGeneratorToolkit.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

/// <summary>
/// Tests for the EntityAnalyzer class.
/// </summary>
public sealed class EntityAnalyzerTests
{
    private readonly EntityAnalyzer _analyzer;

    /// <summary>
    /// Initializes a new instance of the <see cref="EntityAnalyzerTests"/> class.
    /// </summary>
    public EntityAnalyzerTests()
    {
        var mockLogger = new Mock<ILogger<EntityAnalyzer>>();
        _analyzer = new EntityAnalyzer(mockLogger.Object);
    }

    /// <summary>
    /// Verifies that each class in a file receives only the properties declared in its own body.
    /// </summary>
    [Fact]
    public async Task AnalyzeFileAsync_TwoClassesInOneFile_EachClassKeepsOwnProperties()
    {
        // Arrange
        const string content = """
            namespace Sample.Models
            {
                public class First
                {
                    public int Id { get; set; }
                    public string Title { get; set; }
                }

                public class Second
                {
                    public Guid Key { get; set; }
                }
            }
            """;

        // Act
        var entities = (await _analyzer.AnalyzeFileAsync("Models.cs", content)).ToList();

        // Assert
        entities.Should().HaveCount(2);

        var first = entities.Single(e => e.Name == "First");
        first.Properties.Select(p => p.Name).Should().BeEquivalentTo(["Id", "Title"]);

        var second = entities.Single(e => e.Name == "Second");
        second.Properties.Select(p => p.Name).Should().BeEquivalentTo(["Key"]);
    }

    /// <summary>
    /// Verifies that a file-scoped namespace is captured without its trailing semicolon.
    /// </summary>
    [Fact]
    public async Task AnalyzeFileAsync_FileScopedNamespace_ExcludesSemicolon()
    {
        // Arrange
        const string content = """
            namespace Foo.Bar;

            public class Thing
            {
                public int Id { get; set; }
            }
            """;

        // Act
        var entities = (await _analyzer.AnalyzeFileAsync("Thing.cs", content)).ToList();

        // Assert
        entities.Should().ContainSingle()
            .Which.Namespace.Should().Be("Foo.Bar");
    }

    /// <summary>
    /// Verifies that a block-scoped namespace is captured as its dotted name.
    /// </summary>
    [Fact]
    public async Task AnalyzeFileAsync_BlockNamespace_CapturesDottedName()
    {
        // Arrange
        const string content = """
            namespace Foo.Bar
            {
                public class Thing
                {
                    public int Id { get; set; }
                }
            }
            """;

        // Act
        var entities = (await _analyzer.AnalyzeFileAsync("Thing.cs", content)).ToList();

        // Assert
        entities.Should().ContainSingle()
            .Which.Namespace.Should().Be("Foo.Bar");
    }

    /// <summary>
    /// Verifies that nullable reference and value types are recorded with IsNullable set and the '?' removed from Type.
    /// </summary>
    [Fact]
    public async Task AnalyzeFileAsync_NullableProperties_SetsIsNullableAndStripsSuffix()
    {
        // Arrange
        const string content = """
            namespace Foo
            {
                public class Customer
                {
                    public string? Nickname { get; set; }
                    public Address? Home { get; set; }
                    public int Age { get; set; }
                }
            }
            """;

        // Act
        var entity = (await _analyzer.AnalyzeFileAsync("Customer.cs", content)).Single();

        // Assert
        var nickname = entity.Properties.Single(p => p.Name == "Nickname");
        nickname.Type.Should().Be("string");
        nickname.IsNullable.Should().BeTrue();
        nickname.IsRequired.Should().BeFalse();

        var home = entity.Properties.Single(p => p.Name == "Home");
        home.Type.Should().Be("Address");
        home.IsNullable.Should().BeTrue();
        home.IsRequired.Should().BeFalse();

        var age = entity.Properties.Single(p => p.Name == "Age");
        age.Type.Should().Be("int");
        age.IsNullable.Should().BeFalse();
        age.IsRequired.Should().BeTrue();
    }

    /// <summary>
    /// Verifies that only attributes on the lines directly above a class are assigned to it,
    /// and that attributes on a previous class's members are not picked up.
    /// </summary>
    [Fact]
    public async Task AnalyzeFileAsync_AttributesAboveClass_AssignsOnlyDirectlyPrecedingAttributes()
    {
        // Arrange
        const string content = """
            namespace Foo
            {
                [GenerateToString]
                public class First
                {
                    [Key]
                    public int Id { get; set; }
                }

                public class Second
                {
                    public string Name { get; set; }
                }
            }
            """;

        // Act
        var entities = (await _analyzer.AnalyzeFileAsync("Foo.cs", content)).ToList();

        // Assert
        entities.Single(e => e.Name == "First").Attributes.Should().BeEquivalentTo(["GenerateToString"]);
        entities.Single(e => e.Name == "Second").Attributes.Should().BeEmpty();
    }
}
