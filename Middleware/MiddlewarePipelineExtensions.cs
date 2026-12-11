namespace DotNetSourceGeneratorToolkit.Middleware;

public static class MiddlewarePipelineExtensions
{
    /// <summary>
    /// Registers the standard CLI chain: <see cref="ErrorHandlingMiddleware"/>, <see cref="LoggingMiddleware"/>,
    /// <see cref="ValidationMiddleware"/>, then the terminal <see cref="GenerationMiddleware"/>.
    /// The order is significant: <see cref="ValidationMiddleware"/> reads the generation results after calling next,
    /// and error handling must wrap the rest of the chain to catch failures from it.
    /// </summary>
    /// <param name="pipeline">The middleware pipeline.</param>
    /// <returns>The middleware pipeline.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="pipeline"/> is null.</exception>
    public static IMiddlewarePipeline UseGenerationPipeline(this IMiddlewarePipeline pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);

        return pipeline
            .Use<ErrorHandlingMiddleware>()
            .Use<LoggingMiddleware>()
            .Use<ValidationMiddleware>()
            .Use<GenerationMiddleware>();
    }

    /// <summary>
    /// Adds a middleware to the pipeline if the specified condition is true.
    /// </summary>
    /// <param name="pipeline">The middleware pipeline.</param>
    /// <param name="condition">The condition to check.</param>
    /// <param name="middleware">The middleware to add.</param>
    /// <returns>The middleware pipeline.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="pipeline"/> or <paramref name="middleware"/> is null.</exception>
    public static IMiddlewarePipeline UseIf(this IMiddlewarePipeline pipeline, bool condition, IMiddleware middleware)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        ArgumentNullException.ThrowIfNull(middleware);

        if (condition)
        {
            pipeline.Use(middleware);
        }

        return pipeline;
    }

    /// <summary>
    /// Runs the middleware pipeline and returns the result as a task.
    /// </summary>
    /// <param name="pipeline">The middleware pipeline.</param>
    /// <param name="context">The middleware context.</param>
    /// <returns>A task representing the result of running the pipeline.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="pipeline"/> or <paramref name="context"/> is null.</exception>
    public static async Task RunAsync(this MiddlewarePipeline pipeline, MiddlewareContext context)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        ArgumentNullException.ThrowIfNull(context);

        await pipeline.ExecuteAsync(context).ConfigureAwait(false);
    }
}
