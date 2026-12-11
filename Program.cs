#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =====================================================================

using DotNetSourceGeneratorToolkit.Batch;
using DotNetSourceGeneratorToolkit.CLI;
using DotNetSourceGeneratorToolkit.Caching;
using DotNetSourceGeneratorToolkit.Domain;
using DotNetSourceGeneratorToolkit.Events;
using DotNetSourceGeneratorToolkit.Extensions;
using DotNetSourceGeneratorToolkit.Formatters;
using DotNetSourceGeneratorToolkit.Infrastructure;
using DotNetSourceGeneratorToolkit.Integration;
using DotNetSourceGeneratorToolkit.Middleware;
using DotNetSourceGeneratorToolkit.Pipeline;
using DotNetSourceGeneratorToolkit.Repositories;
using DotNetSourceGeneratorToolkit.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DotNetSourceGeneratorToolkit;

class Program
{
    private static ILogger<Program>? _logger;

    static async Task<int> Main(string[] args)
    {
        var services = ConfigureServices();
        var provider = services.BuildServiceProvider();
        using var cancellation = new CancellationTokenSource();
        var exitCode = 0;

        // First Ctrl+C requests a cooperative stop; a second one lets the runtime terminate the process.
        ConsoleCancelEventHandler onCancelKeyPress = (_, e) =>
        {
            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            e.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += onCancelKeyPress;

        try
        {
            _logger = provider.GetRequiredService<ILogger<Program>>();

            // Parse CLI arguments
            var argumentParser = provider.GetRequiredService<ICliArgumentParser>();
            var cliOptions = argumentParser.Parse(args);

            // Handle help and version flags
            if (cliOptions.ShowHelp)
            {
                Console.WriteLine(argumentParser.GetHelpMessage());
                return 0;
            }

            if (cliOptions.ShowVersion)
            {
                Console.WriteLine(argumentParser.GetVersionInfo());
                return 0;
            }

            // Handle stats flag
            if (cliOptions.Stats)
            {
                await HandleStatsCommandAsync(provider, cliOptions);
                return 0;
            }

            // Validate options
            var validationErrors = argumentParser.Validate(cliOptions).ToList();
            if (validationErrors.Count > 0)
            {
                foreach (var error in validationErrors)
                {
                    Console.Error.WriteLine($"Error: {error}");
                }
                return 1;
            }

            // Set dry-run flag on FileSystemService if enabled
            var fileSystemService = provider.GetRequiredService<IFileSystemService>() as FileSystemService;
            if (fileSystemService != null && cliOptions.DryRun)
            {
                fileSystemService.SetDryRun(true);
            }

            // Create middleware context with CLI options
            var context = new MiddlewareContext
            {
                CliOptions = cliOptions,
                RequestId = Guid.NewGuid().ToString(),
                StartTime = DateTime.UtcNow
            };

            _logger.LogInformation("╔════════════════════════════════════════════════╗");
            _logger.LogInformation("║ .NET Source Generator Toolkit ║");
            _logger.LogInformation("║ Roslyn-powered code generation from attributes║");
            _logger.LogInformation("╚════════════════════════════════════════════════╝");
            _logger.LogInformation("Starting source generation toolkit...");
            _logger.LogInformation("Analyzing project: {ProjectPath}", cliOptions.ProjectPath);

            if (cliOptions.DryRun)
            {
                _logger.LogInformation("🔍 Dry-run mode enabled - no files will be written");
            }

            // Scoped services (e.g. IMiddlewarePipeline) must be resolved from a scope, not the root provider.
            await using var scope = provider.CreateAsyncScope();
            var middlewarePipeline = scope.ServiceProvider.GetRequiredService<IMiddlewarePipeline>()
                .UseGenerationPipeline();

            await middlewarePipeline.ExecuteAsync(context).WaitAsync(cancellation.Token);

            if (context.Errors.Count > 0)
            {
                foreach (var error in context.Errors)
                {
                    Console.Error.WriteLine($"Error: {error}");
                }
                return 1;
            }

            if (context.GenerationResults.Count == 0 && !cliOptions.DryRun)
            {
                _logger.LogWarning("No generation results produced");
            }

            _logger.LogInformation("Generation completed successfully!");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            _logger?.LogWarning("Cancelled by user");
            Console.Error.WriteLine("Cancelled.");
            exitCode = 130;
        }
        catch (Exception ex)
        {
            var logger = provider.GetService<ILogger<Program>>();
            logger?.LogError(ex, "Application error occurred");
            Console.Error.WriteLine($"Error: {ex.Message}");
            exitCode = 1;
        }
        finally
        {
            Console.CancelKeyPress -= onCancelKeyPress;
            await provider.DisposeAsync();
        }

        return exitCode;
    }

    static async Task HandleStatsCommandAsync(IServiceProvider provider, CliOptions cliOptions)
    {
        _logger?.LogInformation("📊 Collecting statistics...");

        var formatterFactory = provider.GetRequiredService<IFormatterFactory>();
        var metricsCollector = provider.GetService<GenerationMetricsCollector>();
        var sourceGeneratorService = provider.GetRequiredService<ISourceGeneratorService>();
        var logger = provider.GetRequiredService<ILogger<Program>>();

        // Analyze the project to get project info with proper error handling
        ProjectInfo? projectInfo = null;
        var analysisErrors = new List<string>();
        var analysisDuration = 0L;

        try
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            projectInfo = await sourceGeneratorService.AnalyzeProjectAsync(cliOptions.ProjectPath);
            stopwatch.Stop();
            analysisDuration = stopwatch.ElapsedMilliseconds;

            // Collect any analysis errors that occurred during project analysis
            if (projectInfo.AnalysisErrors.Count > 0)
            {
                analysisErrors.AddRange(projectInfo.AnalysisErrors);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Partial analysis failed for project: {ProjectPath}", cliOptions.ProjectPath);
            analysisErrors.Add($"Partial analysis error: {ex.Message}");
        }

        // Create stats data with proper null safety and edge-case handling
        var statsData = new StatsData
        {
            Timestamp = DateTime.UtcNow,
            ProjectPath = cliOptions.ProjectPath,
            EntityCount = projectInfo?.Entities.Count ?? 0,
            PropertyCount = projectInfo?.Entities.Sum(e => e.Properties.Count) ?? 0,
            GenerationMetrics = metricsCollector?.GetSnapshot(),
            HasAnalysisErrors = analysisErrors.Count > 0,
            AnalysisErrors = analysisErrors
        };

        if (projectInfo != null)
        {
            statsData.ProjectStatistics = projectInfo.GetStatistics();
        }

        // Add analysis duration to metrics if available
        if (statsData.GenerationMetrics != null && analysisDuration > 0)
        {
            // Note: Analysis duration is tracked separately as it's not a generation event
            statsData.AnalysisDurationMs = analysisDuration;
        }

        // Format output
        var format = cliOptions.OutputFormat ?? "Text";
        var formatter = formatterFactory.Create(format);

        var statsResult = new GenerationResult
        {
            EntityName = "stats",
            GeneratorType = GeneratorType.Repository,
            GeneratedCode = statsData.ToString(),
            OutputFilePath = "stats.txt",
            Status = GenerationStatus.Completed,
            CodeLineCount = statsData.ToString().Split(Environment.NewLine).Length,
            GenerationDurationMs = analysisDuration
        };

        var output = formatter.Format([statsResult]);

        Console.WriteLine(output);
    }

    internal static IServiceCollection ConfigureServices()
    {
        var services = new ServiceCollection();

        // Core toolkit registrations (infrastructure, analyzers, repositories, generators)
        // live in one place so the CLI host and embedding hosts cannot drift apart.
        services.AddSourceGeneratorToolkit();

        // CLI-host specific pieces on top of the toolkit
        services.AddLogging();
        services.AddSingleton<IEventPublisher, EventAggregator>();
        services.AddSingleton<GenerationMetricsCollector>();
        services.AddHttpClient<IHttpClientService, HttpClientService>();
        services.AddSingleton<IFormatterFactory, FormatterFactory>();
        services.AddScoped<IWebhookService, WebhookService>();
        services.AddScoped<IMiddlewarePipeline, MiddlewarePipeline>();
        services.AddTransient<ErrorHandlingMiddleware>();
        services.AddTransient<LoggingMiddleware>();
        services.AddTransient<ValidationMiddleware>();
        services.AddScoped<GenerationPipeline>();
        services.AddTransient<GenerationMiddleware>();
        services.AddScoped(typeof(IBatchProcessor<>), typeof(BatchProcessor<>));

        // Register CLI services
        services.AddSingleton<ICliArgumentParser, CliArgumentParser>();

        return services;
    }
}

/// <summary>
/// Data structure for holding statistics to display
/// </summary>
public sealed class StatsData
{
    public DateTime Timestamp { get; set; }
    public string ProjectPath { get; set; } = string.Empty;
    public int EntityCount { get; set; }
    public int PropertyCount { get; set; }
    public GenerationMetricsCollector.MetricsSnapshot? GenerationMetrics { get; set; }
    public ProjectStatistics? ProjectStatistics { get; set; }
    public bool HasAnalysisErrors { get; set; }
    public List<string> AnalysisErrors { get; set; } = new();
    public long AnalysisDurationMs { get; set; }

    public override string ToString()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("📊 Source Generator Toolkit Statistics");
        sb.AppendLine("====================================");
        sb.AppendLine($"Timestamp: {Timestamp:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Project Path: {ProjectPath}");

        if (HasAnalysisErrors)
        {
            sb.AppendLine();
            sb.AppendLine("⚠️ Analysis Warnings:");
            foreach (var error in AnalysisErrors)
            {
                sb.AppendLine($" • {error}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("📈 Entity & Property Counts:");
        sb.AppendLine($" Entities: {EntityCount}");
        sb.AppendLine($" Properties: {PropertyCount}");

        if (ProjectStatistics != null)
        {
            sb.AppendLine();
            sb.AppendLine("📊 Project Statistics:");
            sb.AppendLine($" Total Entities: {ProjectStatistics.TotalEntities}");
            sb.AppendLine($" Total Properties: {ProjectStatistics.TotalProperties}");
            sb.AppendLine($" Successful Generations: {ProjectStatistics.TotalGenerated}");
            sb.AppendLine($" Failed Generations: {ProjectStatistics.TotalFailed}");
            sb.AppendLine($" Success Rate: {ProjectStatistics.SuccessRate:F2}%");
            sb.AppendLine($" Total Code Lines: {ProjectStatistics.TotalCodeLines}");
            sb.AppendLine($" Total Generation Time: {ProjectStatistics.TotalGenerationTime}ms");
        }

        if (AnalysisDurationMs > 0)
        {
            sb.AppendLine();
            sb.AppendLine("⏱️ Analysis Performance:");
            sb.AppendLine($" Analysis Duration: {AnalysisDurationMs}ms");
        }

        if (GenerationMetrics != null)
        {
            sb.AppendLine();
            sb.AppendLine("⚡ Generation Metrics:");
            sb.AppendLine($" Total Generations: {GenerationMetrics.TotalGenerations}");
            sb.AppendLine($" Successful: {GenerationMetrics.SuccessfulGenerations} ({GenerationMetrics.SuccessRate:F1}%)");
            sb.AppendLine($" Failed: {GenerationMetrics.FailedGenerations}");
            sb.AppendLine($" Total Duration: {GenerationMetrics.TotalDurationMs}ms");
            sb.AppendLine($" Average Duration: {GenerationMetrics.AverageDurationMs:F2}ms");
            sb.AppendLine($" First Generation: {GenerationMetrics.FirstGenerationStart?.ToString("yyyy-MM-dd HH:mm:ss") ?? "N/A"}");
            sb.AppendLine($" Last Generation: {GenerationMetrics.LastGenerationEnd.ToString("yyyy-MM-dd HH:mm:ss")}");
            sb.AppendLine($" Generation Rate: {GenerationMetrics.GenerationRatePerHour:F2} gen/hour");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Formats the statistics as JSON for CI ingestion and machine-readable output.
    /// </summary>
    /// <returns>JSON string representation of the statistics</returns>
    public string ToJson()
    {
        var cacheHealth = GenerationMetrics != null
            ? CacheHealthDiagnostics.FromMetrics(GenerationMetrics)
            : null;

        var stats = new
        {
            timestamp = Timestamp.ToString("yyyy-MM-dd HH:mm:ss"),
            projectPath = ProjectPath,
            analysis = new
            {
                hasErrors = HasAnalysisErrors,
                errorCount = AnalysisErrors.Count,
                errors = HasAnalysisErrors ? AnalysisErrors : null,
                durationMs = AnalysisDurationMs
            },
            entityCounts = new
            {
                entities = EntityCount,
                properties = PropertyCount
            },
            projectStatistics = ProjectStatistics != null ? new
            {
                totalEntities = ProjectStatistics.TotalEntities,
                totalProperties = ProjectStatistics.TotalProperties,
                totalGenerated = ProjectStatistics.TotalGenerated,
                totalFailed = ProjectStatistics.TotalFailed,
                successRate = ProjectStatistics.SuccessRate,
                totalCodeLines = ProjectStatistics.TotalCodeLines,
                totalGenerationTimeMs = ProjectStatistics.TotalGenerationTime
            } : null,
            generationMetrics = GenerationMetrics != null ? new
            {
                totalGenerations = GenerationMetrics.TotalGenerations,
                successfulGenerations = GenerationMetrics.SuccessfulGenerations,
                failedGenerations = GenerationMetrics.FailedGenerations,
                successRate = GenerationMetrics.SuccessRate,
                totalDurationMs = GenerationMetrics.TotalDurationMs,
                averageDurationMs = GenerationMetrics.AverageDurationMs,
                firstGenerationStart = GenerationMetrics.FirstGenerationStart?.ToString("yyyy-MM-dd HH:mm:ss"),
                lastGenerationEnd = GenerationMetrics.LastGenerationEnd.ToString("yyyy-MM-dd HH:mm:ss"),
                generationRatePerHour = GenerationMetrics.GenerationRatePerHour,
                forcedRegenerations = GenerationMetrics.ForcedRegenerations,
                generatorRegenerationCounts = GenerationMetrics.GeneratorRegenerationCounts,
                nonEquatableModelViolations = GenerationMetrics.NonEquatableModelViolations,
                generatorStageDurations = GenerationMetrics.GeneratorStageDurations
            } : null,
            cacheHealth = cacheHealth != null ? new
            {
                isHealthy = cacheHealth.IsCacheHealthy,
                healthSummary = cacheHealth.HealthSummary,
                forcedRegenerations = cacheHealth.ForcedRegenerations,
                forcedRegenerationRate = cacheHealth.ForcedRegenerationRate,
                nonEquatableModelViolations = cacheHealth.NonEquatableModelViolations,
                generatorStageDurations = cacheHealth.GeneratorStageDurations
            } : null
        };

        return System.Text.Json.JsonSerializer.Serialize(stats, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        });
    }
}
