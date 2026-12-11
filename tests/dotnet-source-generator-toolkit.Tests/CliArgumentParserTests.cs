#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using DotNetSourceGeneratorToolkit.CLI;
using FluentAssertions;
using Xunit;

namespace DotNetSourceGeneratorToolkit.Tests;

/// <summary>
/// Contains unit tests for the <see cref="CliArgumentParser"/> class.
/// Covers every flag and value option, the positional project path, and the
/// parse errors reported for unknown options, missing values and invalid integers.
/// </summary>
public class CliArgumentParserTests
{
    private readonly CliArgumentParser _parser = new();

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    public void Parse_HelpFlag_SetsShowHelp(string flag)
    {
        // Arrange
        var args = new[] { flag };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.ShowHelp.Should().BeTrue();
        options.ParseErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("-v")]
    [InlineData("--version")]
    public void Parse_VersionFlag_SetsShowVersion(string flag)
    {
        // Arrange
        var args = new[] { flag };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.ShowVersion.Should().BeTrue();
        options.ParseErrors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_VerboseFlag_SetsVerbose()
    {
        // Arrange
        var args = new[] { "--verbose" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.Verbose.Should().BeTrue();
        options.ParseErrors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_DryRunFlag_SetsDryRun()
    {
        // Arrange
        var args = new[] { "--dry-run" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.DryRun.Should().BeTrue();
        options.ParseErrors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_ValidateOnlyFlag_SetsValidateOnly()
    {
        // Arrange
        var args = new[] { "--validate-only" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.ValidateOnly.Should().BeTrue();
        options.ParseErrors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_StatsFlag_SetsStats()
    {
        // Arrange
        var args = new[] { "--stats" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.Stats.Should().BeTrue();
        options.ParseErrors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_GenerateDtosFlag_SetsGenerateDtos()
    {
        // Arrange
        var args = new[] { "--generate-dtos" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.GenerateDtos.Should().BeTrue();
        options.ParseErrors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_NoRecursiveFlag_ClearsRecursive()
    {
        // Arrange
        var args = new[] { "--no-recursive" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.Recursive.Should().BeFalse();
        options.ParseErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("-p")]
    [InlineData("--path")]
    public void Parse_PathOption_SetsProjectPath(string flag)
    {
        // Arrange
        var args = new[] { flag, "/src/app" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.ProjectPath.Should().Be("/src/app");
        options.ParseErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("-o")]
    [InlineData("--output")]
    public void Parse_OutputOption_SetsOutputPath(string flag)
    {
        // Arrange
        var args = new[] { flag, "./Generated" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.OutputPath.Should().Be("./Generated");
        options.ParseErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("-f")]
    [InlineData("--format")]
    public void Parse_FormatOption_SetsOutputFormat(string flag)
    {
        // Arrange
        var args = new[] { flag, "Json" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.OutputFormat.Should().Be("Json");
        options.ParseErrors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_GeneratorsOption_TrimsEntries()
    {
        // Arrange
        var args = new[] { "--generators", "Repository, Mapper ,Validator" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.GeneratorTypes.Should().Equal("Repository", "Mapper", "Validator");
        options.ParseErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("-n")]
    [InlineData("--namespace")]
    public void Parse_NamespaceOption_SetsNamespaceOverride(string flag)
    {
        // Arrange
        var args = new[] { flag, "Contoso.Generated" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.NamespaceOverride.Should().Be("Contoso.Generated");
        options.ParseErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("-c")]
    [InlineData("--config")]
    public void Parse_ConfigOption_SetsConfigFile(string flag)
    {
        // Arrange
        var args = new[] { flag, "toolkit.json" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.ConfigFile.Should().Be("toolkit.json");
        options.ParseErrors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_ParallelismOption_SetsDegreeOfParallelism()
    {
        // Arrange
        var args = new[] { "--parallelism", "3" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.DegreeOfParallelism.Should().Be(3);
        options.ParseErrors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_PositionalArgument_SetsProjectPath()
    {
        // Arrange
        var args = new[] { "/src/app", "--verbose" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.ProjectPath.Should().Be("/src/app");
        options.Verbose.Should().BeTrue();
        options.ParseErrors.Should().BeEmpty();
    }

    [Fact]
    public void Parse_SecondPositionalArgument_AddsUnexpectedArgumentError()
    {
        // Arrange
        var args = new[] { "/src/app", "/src/other" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.ProjectPath.Should().Be("/src/app");
        options.ParseErrors.Should().Equal("Unexpected argument '/src/other'");
    }

    [Fact]
    public void Parse_UnknownOption_AddsUnknownOptionError()
    {
        // Arrange
        var args = new[] { "--ouput", "./gen" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.ParseErrors.Should().Contain("Unknown option '--ouput'");
        options.OutputPath.Should().BeNull();
    }

    [Fact]
    public void Parse_ValueOptionAsLastArgument_AddsRequiresValueError()
    {
        // Arrange
        var args = new[] { "--verbose", "-o" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.ParseErrors.Should().Equal("Option '-o' requires a value");
        options.OutputPath.Should().BeNull();
        options.Verbose.Should().BeTrue();
    }

    [Fact]
    public void Parse_InvalidParallelismValue_AddsInvalidIntegerError()
    {
        // Arrange
        var args = new[] { "--parallelism", "abc" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.ParseErrors.Should().Equal("Invalid integer for --parallelism: 'abc'");
        options.DegreeOfParallelism.Should().Be(Environment.ProcessorCount);
    }

    [Fact]
    public void Parse_ValidArguments_LeavesParseErrorsEmpty()
    {
        // Arrange
        var args = new[] { "-p", "/src/app", "-f", "Json", "--generators", "Mapper", "--dry-run" };

        // Act
        var options = _parser.Parse(args);

        // Assert
        options.ParseErrors.Should().BeEmpty();
    }

    [Fact]
    public void Validate_OptionsWithParseErrors_ReturnsParseErrors()
    {
        // Arrange
        var options = _parser.Parse(new[] { "--ouput", "./gen", "--parallelism", "abc" });

        // Act
        var errors = _parser.Validate(options).ToList();

        // Assert
        errors.Should().Contain("Unknown option '--ouput'");
        errors.Should().Contain("Invalid integer for --parallelism: 'abc'");
    }

    [Fact]
    public void Validate_CleanOptions_ReturnsNoErrors()
    {
        // Arrange
        var options = _parser.Parse(new[] { "--verbose" });

        // Act
        var errors = _parser.Validate(options).ToList();

        // Assert
        errors.Should().BeEmpty();
    }
}
