#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using DotNetSourceGeneratorToolkit.Domain;
using DotNetSourceGeneratorToolkit.Infrastructure;
using DotNetSourceGeneratorToolkit.Services;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace DotNetSourceGeneratorToolkit.Pipeline;

/// <summary>
/// Orchestrates the complete code generation pipeline from analysis to output.
/// Coordinates all services and manages the generation workflow.
/// </summary>
public sealed partial class GenerationPipeline
{
    private readonly ISourceGeneratorService _generatorService;
    private readonly IRepositoryGeneratorService _repositoryGenerator;
    private readonly IMapperGeneratorService _mapperGenerator;
    private readonly IValidatorGeneratorService _validatorGenerator;
    private readonly ISerializerGeneratorService _serializerGenerator;
    private readonly IFileSystemService _fileSystemService;
    private readonly ILogger<GenerationPipeline> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="GenerationPipeline"/> class.
    /// </summary>
    /// <param name="generatorService">The source generator service.</param>
    /// <param name="repositoryGenerator">The repository generator service.</param>
    /// <param name="mapperGenerator">The mapper generator service.</param>
    /// <param name="validatorGenerator">The validator generator service.</param>
    /// <param name="serializerGenerator">The serializer generator service.</param>
    /// <param name="fileSystemService">The file system service.</param>
    /// <param name="logger">The logger.</param>
    /// <exception cref="ArgumentNullException">Thrown when any of the parameters are null.</exception>
    public GenerationPipeline(
        ISourceGeneratorService generatorService,
        IRepositoryGeneratorService repositoryGenerator,
        IMapperGeneratorService mapperGenerator,
        IValidatorGeneratorService validatorGenerator,
        ISerializerGeneratorService serializerGenerator,
        IFileSystemService fileSystemService,
        ILogger<GenerationPipeline> logger)
    {
        _generatorService = generatorService ?? throw new ArgumentNullException(nameof(generatorService));
        _repositoryGenerator = repositoryGenerator ?? throw new ArgumentNullException(nameof(repositoryGenerator));
        _mapperGenerator = mapperGenerator ?? throw new ArgumentNullException(nameof(mapperGenerator));
        _validatorGenerator = validatorGenerator ?? throw new ArgumentNullException(nameof(validatorGenerator));
        _serializerGenerator = serializerGenerator ?? throw new ArgumentNullException(nameof(serializerGenerator));
        _fileSystemService = fileSystemService ?? throw new ArgumentNullException(nameof(fileSystemService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Execute the complete generation pipeline for a project.
    /// </summary>
    /// <param name="projectPath">The path to the project to generate code for.</param>
    /// <param name="outputPath">The path to write the generated files to. If null or empty, no files will be written.</param>
    /// <param name="generatorTypes">Generator names to keep (matched case-insensitively against <see cref="GeneratorType"/>).
    /// Null or empty keeps all generators. An unknown name fails the run with an error result before analysis starts.</param>
    /// <param name="dryRun">If true, the pipeline will run without writing any files.</param>
    /// <returns>A <see cref="PipelineResult"/> containing the results of the pipeline execution.</returns>
    public async Task<PipelineResult> ExecuteAsync(
        string projectPath,
        string? outputPath = null,
        IEnumerable<string>? generatorTypes = null,
        bool dryRun = false)
    {
        var result = new PipelineResult();
        var stopwatch = Stopwatch.StartNew();

        try
        {
            LoggerMessages.StartingGenerationPipeline(_logger, projectPath);

            var requestedGenerators = ParseGeneratorTypes(generatorTypes);

            // Phase 1: Analyze project
            var projectInfo = await _generatorService.AnalyzeProjectAsync(projectPath);
            result.EntitiesFound = projectInfo.Entities.Count;

            if (projectInfo.Entities.Count == 0)
            {
                LoggerMessages.NoEntitiesFound(_logger);
                result.IsSuccessful = true;
                return result;
            }

            LoggerMessages.AnalyzeProjectCompleted(_logger, projectInfo.Entities.Count);

            // Phase 2: Generate code
            var generationResults = (await _generatorService.GenerateAllAsync(projectInfo))
                .Where(r => requestedGenerators is null || requestedGenerators.Contains(r.GeneratorType))
                .ToList();
            result.GeneratedFiles = generationResults.Count;
            result.GenerationResults = generationResults;

            LoggerMessages.CodeGenerationCompleted(_logger, generationResults.Count);

            // Phase 3: Write results (unless dry-run)
            int written = 0;
            if (!dryRun && !string.IsNullOrEmpty(outputPath))
            {
                written = await WriteGeneratedFilesAsync(generationResults, outputPath);
            }

            LoggerMessages.FileWritingCompleted(_logger, written);

            stopwatch.Stop();
            result.IsSuccessful = true;
            result.FilesWritten = written;
            result.ExecutedAt = DateTime.UtcNow;
            LoggerMessages.PipelineCompletedSuccessfully(_logger, stopwatch.ElapsedMilliseconds, result.EntitiesFound, result.GeneratedFiles);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            result.IsSuccessful = false;
            result.ErrorMessage = ex.Message;
            result.ExecutedAt = DateTime.UtcNow;
            LoggerMessages.PipelineExecutionFailed(_logger, stopwatch.ElapsedMilliseconds, ex);
        }

        return result;
    }

    /// <summary>
    /// Maps requested generator names to <see cref="GeneratorType"/> values, ignoring case.
    /// Returns null when no names were requested, meaning all generators.
    /// </summary>
    /// <param name="names">The names of the generators to parse.</param>
    /// <returns>A <see cref="HashSet{T}"/> of <see cref="GeneratorType"/> values, or null if no names were requested.</returns>
    /// <exception cref="InvalidOperationException">A name does not match any <see cref="GeneratorType"/> value.</exception>
    private static HashSet<GeneratorType>? ParseGeneratorTypes(IEnumerable<string>? names)
    {
        if (names is null)
            return null;

        var requested = names.ToList();
        if (requested.Count == 0)
            return null;

        var validNames = Enum.GetNames<GeneratorType>();
        var validValues = Enum.GetValues<GeneratorType>();
        var selected = new HashSet<GeneratorType>();
        var unknown = new List<string>();

        foreach (var name in requested)
        {
            var index = Array.FindIndex(validNames, valid => string.Equals(valid, name, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                unknown.Add(name);
            else
                selected.Add(validValues[index]);
        }

        if (unknown.Count > 0)
        {
            throw new InvalidOperationException(
                $"Unknown generator type(s): {string.Join(", ", unknown)}. Valid values: {string.Join(", ", validNames)}.");
        }

        return selected;
    }

    /// <summary>
    /// Writes the generated files to the specified output path.
    /// </summary>
    /// <param name="results">The generation results to write.</param>
    /// <param name="outputPath">The path to write the files to.</param>
    /// <returns>The number of files written.</returns>
    private async Task<int> WriteGeneratedFilesAsync(IEnumerable<GenerationResult> results, string outputPath)
    {
        int filesWritten = 0;

        // Only the file name of OutputFilePath is used, so the output directory is flat. Two results that share
        // a file name (e.g. Sales/Customer and Crm/Customer) map to the same destination. The first one written
        // wins; later duplicates are skipped with a warning instead of silently overwriting it. Destinations are
        // compared case-insensitively on Windows and macOS (default case-insensitive file systems), ordinally elsewhere.
        var comparer = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;
        var writtenPaths = new HashSet<string>(comparer);

        foreach (var result in results)
        {
            if (string.IsNullOrEmpty(result.OutputFilePath) || string.IsNullOrEmpty(result.GeneratedCode))
                continue;

            try
            {
                var outputFile = Path.Combine(outputPath, Path.GetFileName(result.OutputFilePath));
                if (writtenPaths.Contains(outputFile))
                {
                    LoggerMessages.DuplicateGeneratedFile(_logger, result.OutputFilePath, outputFile);
                    continue;
                }

                await _fileSystemService.WriteFileAsync(outputFile, result.GeneratedCode);
                writtenPaths.Add(outputFile);
                filesWritten++;
                LoggerMessages.GeneratedFile(_logger, outputFile);
            }
            catch (Exception ex)
            {
                LoggerMessages.FailedToWriteGeneratedFile(_logger, result.OutputFilePath, ex);
            }
        }

        return filesWritten;
    }

    // Logger messages
    private static partial class LoggerMessages
    {
        [LoggerMessage(EventId = 0, Level = LogLevel.Information, Message = "Starting generation pipeline for: {ProjectPath}")]
        public static partial void StartingGenerationPipeline(ILogger logger, string projectPath);

        [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Pipeline completed successfully in {ElapsedMs}ms: {Entities} entities, {Files} files generated")]
        public static partial void PipelineCompletedSuccessfully(ILogger logger, long elapsedMs, int entities, int files);

        [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = "Pipeline execution failed after {ElapsedMs}ms")]
        public static partial void PipelineExecutionFailed(ILogger logger, long elapsedMs, Exception ex);

        [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "No entities found in project")]
        public static partial void NoEntitiesFound(ILogger logger);

        [LoggerMessage(EventId = 4, Level = LogLevel.Information, Message = "Generated file: {OutputFile}")]
        public static partial void GeneratedFile(ILogger logger, string outputFile);

        [LoggerMessage(EventId = 5, Level = LogLevel.Error, Message = "Failed to write generated file: {OutputPath}")]
        public static partial void FailedToWriteGeneratedFile(ILogger logger, string outputPath, Exception ex);

        [LoggerMessage(EventId = 6, Level = LogLevel.Debug, Message = "Analyze project completed: {EntityCount} entities found")]
        public static partial void AnalyzeProjectCompleted(ILogger logger, int entityCount);

        [LoggerMessage(EventId = 7, Level = LogLevel.Debug, Message = "Code generation completed: {GeneratedCount} files generated")]
        public static partial void CodeGenerationCompleted(ILogger logger, int generatedCount);

        [LoggerMessage(EventId = 8, Level = LogLevel.Debug, Message = "File writing completed: {WrittenCount} files written")]
        public static partial void FileWritingCompleted(ILogger logger, int writtenCount);

        [LoggerMessage(EventId = 9, Level = LogLevel.Warning, Message = "Skipping {OutputPath}: a file named {OutputFile} was already written in this run")]
        public static partial void DuplicateGeneratedFile(ILogger logger, string outputPath, string outputFile);
    }
}

/// <summary>
/// Result of pipeline execution.
/// </summary>
public sealed class PipelineResult
{
    /// <summary>
    /// Gets or sets a value indicating whether the pipeline execution was successful.
    /// </summary>
    public bool IsSuccessful { get; set; }

    /// <summary>
    /// Gets or sets the number of entities found in the project.
    /// </summary>
    public int EntitiesFound { get; set; }

    /// <summary>
    /// Gets or sets the number of files generated.
    /// </summary>
    public int GeneratedFiles { get; set; }

    /// <summary>
    /// Gets the generation results after generator filtering, whether or not they were written
    /// (dry runs and runs without an output path still populate them). Empty when the run stopped
    /// before generation, for example because analysis failed or no entities were found.
    /// </summary>
    public List<GenerationResult> GenerationResults { get; set; } = new();

    /// <summary>
    /// Gets or sets the number of files written.
    /// </summary>
    public int FilesWritten { get; set; }

    /// <summary>
    /// Gets or sets the error message if the pipeline execution failed.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Gets or sets the date and time when the pipeline was executed.
    /// </summary>
    public DateTime ExecutedAt { get; set; } = DateTime.UtcNow;
}
