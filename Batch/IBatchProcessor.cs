#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace DotNetSourceGeneratorToolkit.Batch;

/// <summary>
/// Contract for processing items in batches with error handling and progress tracking.
/// Enables efficient processing of large collections with resource controls.
/// </summary>
public interface IBatchProcessor<T>
{
    /// <summary>
    /// Process items in batches with progress reporting.
    /// </summary>
    /// <param name="items">Items to process</param>
    /// <param name="processor">Async function to process each item</param>
    /// <param name="batchSize">Number of items to process in parallel</param>
    /// <param name="progress">Optional progress reporting callback</param>
    /// <returns>List of processing results</returns>
    Task<IEnumerable<BatchResult<T>>> ProcessAsync(
        IEnumerable<T> items,
        Func<T, Task> processor,
        int batchSize = 10,
        IProgress<BatchProgress>? progress = null);

    /// <summary>
    /// Process items in batches with progress reporting and cooperative cancellation.
    /// </summary>
    /// <param name="items">Items to process</param>
    /// <param name="processor">Async function to process each item; receives the cancellation token</param>
    /// <param name="batchSize">Number of items to process in parallel</param>
    /// <param name="progress">Optional progress reporting callback, invoked once after each completed batch</param>
    /// <param name="cancellationToken">Checked before each batch starts and passed to the processor</param>
    /// <returns>List of processing results</returns>
    /// <exception cref="OperationCanceledException">
    /// The token was cancelled. Thrown before the next batch starts, or propagated from a processor
    /// that threw because of the token; such cancellations are not recorded as item failures.
    /// </exception>
    Task<IEnumerable<BatchResult<T>>> ProcessAsync(
        IEnumerable<T> items,
        Func<T, CancellationToken, Task> processor,
        int batchSize = 10,
        IProgress<BatchProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Result of processing a single batch item.
/// </summary>
public sealed class BatchResult<T>
{
    public T Item { get; set; } = default!;
    public bool IsSuccessful { get; set; }
    public string? ErrorMessage { get; set; }
    public long ExecutionTimeMs { get; set; }

    /// <summary>
    /// The exception thrown by the processor, with its original type and stack trace.
    /// Null when the item succeeded.
    /// </summary>
    public Exception? Exception { get; set; }
}

/// <summary>
/// Progress report for batch processing.
/// </summary>
public sealed class BatchProgress
{
    public int ProcessedCount { get; set; }
    public int TotalCount { get; set; }
    public int ErrorCount { get; set; }
    public double PercentComplete => TotalCount > 0 ? (double)ProcessedCount / TotalCount * 100 : 0;
}
