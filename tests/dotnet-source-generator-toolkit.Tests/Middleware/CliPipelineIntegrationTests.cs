#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using DotNetSourceGeneratorToolkit.CLI;
using DotNetSourceGeneratorToolkit.Middleware;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DotNetSourceGeneratorToolkit.Tests.Middleware;

/// <summary>
/// Integration tests that build the DI container the same way the CLI host does and run the
/// middleware chain against a real project directory on disk.
/// </summary>
public sealed class CliPipelineIntegrationTests : IDisposable
{
    // FileSystemService only reads and writes under the current directory, so the temp tree lives there too.
    private readonly string _root = Path.Combine(Directory.GetCurrentDirectory(), "sgtk-cli-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task ExecuteAsync_WithAttributedEntity_WritesGeneratedFileToOutputDirectory()
    {
        // Arrange
        var projectDir = Path.Combine(_root, "project");
        var outputDir = Path.Combine(_root, "output");
        Directory.CreateDirectory(projectDir);
        Directory.CreateDirectory(outputDir);

        await File.WriteAllTextAsync(Path.Combine(projectDir, "Customer.cs"), """
            [GenerateRepository]
            public class Customer
            {
                public int Id { get; set; }
                public string Name { get; set; } = string.Empty;
            }
            """);

        var services = Program.ConfigureServices();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var pipeline = scope.ServiceProvider.GetRequiredService<IMiddlewarePipeline>().UseGenerationPipeline();
        var context = new MiddlewareContext
        {
            CliOptions = new CliOptions { ProjectPath = projectDir, OutputPath = outputDir }
        };

        // Act
        await pipeline.ExecuteAsync(context);

        // Assert
        context.Errors.Should().BeEmpty();
        context.GenerationResults.Should().NotBeEmpty();
        Directory.GetFiles(outputDir, "*.cs")
            .Select(Path.GetFileName)
            .Should().Contain(name => name!.Contains("Customer", StringComparison.Ordinal));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
