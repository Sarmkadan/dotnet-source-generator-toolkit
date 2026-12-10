#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using DotNetSourceGeneratorToolkit.Domain;
using DotNetSourceGeneratorToolkit.Infrastructure;
using DotNetSourceGeneratorToolkit.Pipeline;
using DotNetSourceGeneratorToolkit.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace DotNetSourceGeneratorToolkit.Tests.Pipeline;

public sealed class GenerationPipelineTests
{
    private readonly Mock<ISourceGeneratorService> _generatorServiceMock;
    private readonly Mock<IFileSystemService> _fileSystemServiceMock;
    private readonly Mock<ILogger<GenerationPipeline>> _loggerMock;
    private readonly GenerationPipeline _pipeline;

    public GenerationPipelineTests()
    {
        _generatorServiceMock = new Mock<ISourceGeneratorService>();
        _fileSystemServiceMock = new Mock<IFileSystemService>();
        _loggerMock = new Mock<ILogger<GenerationPipeline>>();

        _pipeline = new GenerationPipeline(
            _generatorServiceMock.Object,
            new Mock<IRepositoryGeneratorService>().Object,
            new Mock<IMapperGeneratorService>().Object,
            new Mock<IValidatorGeneratorService>().Object,
            new Mock<ISerializerGeneratorService>().Object,
            _fileSystemServiceMock.Object,
            _loggerMock.Object);
    }

    [Fact]
    public async Task ExecuteAsync_WhenGenerationSucceeds_ReturnsSuccessfulResultWithCounts()
    {
        // Arrange
        const string outputPath = "/out";
        var projectInfo = CreateProjectInfo("Customer", "Order");
        var generated = new List<GenerationResult>
        {
            new() { OutputFilePath = "CustomerRepository.g.cs", GeneratedCode = "class A {}" },
            new() { OutputFilePath = "OrderRepository.g.cs", GeneratedCode = "class B {}" },
        };

        _generatorServiceMock.Setup(s => s.AnalyzeProjectAsync(It.IsAny<string>())).ReturnsAsync(projectInfo);
        _generatorServiceMock.Setup(s => s.GenerateAllAsync(projectInfo)).ReturnsAsync(generated);
        _fileSystemServiceMock.Setup(f => f.WriteFileAsync(It.IsAny<string>(), It.IsAny<string>())).Returns(Task.CompletedTask);

        // Act
        var result = await _pipeline.ExecuteAsync("/project", outputPath);

        // Assert
        result.IsSuccessful.Should().BeTrue();
        result.ErrorMessage.Should().BeNull();
        result.EntitiesFound.Should().Be(2);
        result.GeneratedFiles.Should().Be(2);
        result.FilesWritten.Should().Be(2);
        result.ExecutedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));

        _fileSystemServiceMock.Verify(f => f.WriteFileAsync(Path.Combine(outputPath, "CustomerRepository.g.cs"), "class A {}"), Times.Once);
        _fileSystemServiceMock.Verify(f => f.WriteFileAsync(Path.Combine(outputPath, "OrderRepository.g.cs"), "class B {}"), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenAnalyzeProjectThrows_ReturnsFailedResultWithErrorMessage()
    {
        // Arrange
        _generatorServiceMock
            .Setup(s => s.AnalyzeProjectAsync(It.IsAny<string>()))
            .ThrowsAsync(new InvalidOperationException("analysis boom"));

        // Act
        var result = await _pipeline.ExecuteAsync("/project", "/out");

        // Assert
        result.IsSuccessful.Should().BeFalse();
        result.ErrorMessage.Should().Be("analysis boom");
        result.EntitiesFound.Should().Be(0);
        result.GeneratedFiles.Should().Be(0);
        result.FilesWritten.Should().Be(0);
        result.ExecutedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));

        _generatorServiceMock.Verify(s => s.GenerateAllAsync(It.IsAny<ProjectInfo>()), Times.Never);
        _fileSystemServiceMock.Verify(f => f.WriteFileAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoEntitiesFound_ReturnsSuccessfulEmptyResult()
    {
        // Arrange
        var projectInfo = CreateProjectInfo();
        _generatorServiceMock.Setup(s => s.AnalyzeProjectAsync(It.IsAny<string>())).ReturnsAsync(projectInfo);

        // Act
        var result = await _pipeline.ExecuteAsync("/project", "/out");

        // Assert
        result.IsSuccessful.Should().BeTrue();
        result.ErrorMessage.Should().BeNull();
        result.EntitiesFound.Should().Be(0);
        result.GeneratedFiles.Should().Be(0);
        result.FilesWritten.Should().Be(0);

        _generatorServiceMock.Verify(s => s.GenerateAllAsync(It.IsAny<ProjectInfo>()), Times.Never);
    }

    private static ProjectInfo CreateProjectInfo(params string[] entityNames)
    {
        var projectInfo = new ProjectInfo();
        foreach (var name in entityNames)
        {
            projectInfo.Entities.Add(new Entity { Name = name });
        }

        return projectInfo;
    }
}
