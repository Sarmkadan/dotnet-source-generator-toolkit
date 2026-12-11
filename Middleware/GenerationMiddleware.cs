#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using DotNetSourceGeneratorToolkit.Pipeline;

namespace DotNetSourceGeneratorToolkit.Middleware;

/// <summary>
/// Terminal middleware that runs the generation pipeline for the CLI options in the context.
/// It does not call the next delegate, so it must be the last middleware in the chain.
/// Results and errors from the run are copied into the context.
/// </summary>
public sealed class GenerationMiddleware : IMiddleware
{
    private readonly GenerationPipeline _generationPipeline;

    public GenerationMiddleware(GenerationPipeline generationPipeline)
    {
        _generationPipeline = generationPipeline ?? throw new ArgumentNullException(nameof(generationPipeline));
    }

    public async Task InvokeAsync(MiddlewareContext context, MiddlewareDelegate next)
    {
        var options = context.CliOptions;
        if (options is null)
        {
            context.AddError("CLI options are not set in context");
            return;
        }

        var result = await _generationPipeline.ExecuteAsync(
            options.ProjectPath,
            options.OutputPath,
            options.GeneratorTypes,
            options.DryRun);

        context.GenerationResults.AddRange(result.GenerationResults);

        if (!result.IsSuccessful)
        {
            context.AddError(result.ErrorMessage ?? "Generation pipeline failed");
        }
    }
}
