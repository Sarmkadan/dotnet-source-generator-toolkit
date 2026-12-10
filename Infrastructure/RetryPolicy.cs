#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.IO;
using DotNetSourceGeneratorToolkit.Exceptions;

namespace DotNetSourceGeneratorToolkit.Infrastructure;

/// <summary>
/// Provides a retry policy for handling transient file system failures with exponential backoff.
/// Retries on IOException, UnauthorizedAccessException, and sharing violations (HRESULT 0x80070020).
/// Does not retry on DirectoryNotFoundException, FileNotFoundException, or path format errors.
/// </summary>
public sealed class RetryPolicy : IRetryPolicy
{
    private const int MaxAttempts = 3;
    private readonly int _maxAttempts;
    private readonly bool _enableLogging;

    /// <summary>
    /// Initializes a new instance of the <see cref="RetryPolicy"/> class.
    /// </summary>
    /// <param name="maxAttempts">Maximum number of retry attempts. Default is 3.</param>
    /// <param name="enableLogging">Whether to log retry attempts. Default is true.</param>
    public RetryPolicy(int maxAttempts = MaxAttempts, bool enableLogging = true)
    {
        if (maxAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAttempts), "Max attempts must be at least 1");
        }

        _maxAttempts = maxAttempts;
        _enableLogging = enableLogging;
    }

    /// <summary>
    /// Determines whether a given exception represents a transient error that should be retried.
    /// </summary>
    /// <param name="exception">The exception to evaluate.</param>
    /// <returns>True if the exception is transient and should be retried; otherwise, false.</returns>
    public bool IsTransientError(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        // Don't retry on these - they indicate permanent issues
        if (exception is DirectoryNotFoundException or FileNotFoundException or PathTooLongException)
        {
            return false;
        }

        // Retry on IOException (including sharing violations)
        if (exception is IOException)
        {
            return true;
        }

        // Retry on UnauthorizedAccessException (common when antivirus temporarily locks files)
        if (exception is UnauthorizedAccessException)
        {
            return true;
        }

        // Check for sharing violation HRESULT (0x80070020)
        if (exception is System.Runtime.InteropServices.COMException comEx &&
            comEx.HResult == unchecked((int)0x80070020))
        {
            return true;
        }

        // Check for sharing violation HRESULT in Win32Exception
        if (exception is System.ComponentModel.Win32Exception win32Ex &&
            win32Ex.NativeErrorCode == 0x20) // ERROR_SHARING_VIOLATION
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Gets the delay duration for a retry attempt using exponential backoff.
    /// Attempt 1: 50ms
    /// Attempt 2: 150ms
    /// Attempt 3+: 450ms
    /// </summary>
    /// <param name="attempt">The retry attempt number (1-based).</param>
    /// <returns>The delay duration before the next retry attempt.</returns>
    public TimeSpan GetDelay(int attempt)
    {
        if (attempt < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(attempt), "Attempt must be at least 1");
        }

        // Exponential backoff with jitter
        var baseDelay = attempt switch
        {
            1 => 50,
            2 => 150,
            _ => 450
        };

        // Add jitter to prevent thundering herd
        var jitter = Random.Shared.Next(0, 50);
        var totalDelayMs = baseDelay + jitter;

        return TimeSpan.FromMilliseconds(totalDelayMs);
    }

    /// <summary>
    /// Executes an action with retry logic.
    /// </summary>
    /// <param name="action">The action to execute.</param>
    /// <param name="filePath">The file path associated with the operation (for error reporting).</param>
    /// <returns>A task representing the operation.</returns>
    /// <exception cref="FileSystemException">Thrown when every attempt fails with a transient error.</exception>
    public async Task ExecuteAsync(Func<Task> action, string filePath)
    {
        ArgumentNullException.ThrowIfNull(action);

        await ExecuteWithRetryAsync(async () =>
        {
            await action();
            return true;
        }, filePath);
    }

    /// <summary>
    /// Executes a function with retry logic.
    /// </summary>
    /// <typeparam name="T">The return type of the function.</typeparam>
    /// <param name="func">The function to execute.</param>
    /// <param name="filePath">The file path associated with the operation (for error reporting).</param>
    /// <returns>A task representing the result of the function.</returns>
    /// <exception cref="FileSystemException">Thrown when every attempt fails with a transient error.</exception>
    public async Task<T> ExecuteAsync<T>(Func<Task<T>> func, string filePath)
    {
        ArgumentNullException.ThrowIfNull(func);

        return await ExecuteWithRetryAsync(func, filePath);
    }

    /// <summary>
    /// Runs the operation until it succeeds, a non-transient exception escapes, or the attempt limit is reached.
    /// The backoff delay for each retry is computed once and used for both the log line and the wait.
    /// </summary>
    /// <typeparam name="T">The return type of the operation.</typeparam>
    /// <param name="operation">The operation to run.</param>
    /// <param name="filePath">The file path associated with the operation (for error reporting).</param>
    /// <returns>The result of the first successful attempt.</returns>
    /// <exception cref="FileSystemException">Thrown when every attempt fails with a transient error; the last error is the inner exception.</exception>
    private async Task<T> ExecuteWithRetryAsync<T>(Func<Task<T>> operation, string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        Exception? lastException = null;

        for (var attempt = 1; attempt <= _maxAttempts; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (Exception ex) when (IsTransientError(ex))
            {
                lastException = ex;

                if (attempt == _maxAttempts)
                {
                    break;
                }

                var delay = GetDelay(attempt);

                if (_enableLogging)
                {
                    Console.Error.WriteLine(
                        "[Retry {0}/{1}] Transient error on '{2}': {3}. Retrying in {4}ms...",
                        attempt,
                        _maxAttempts,
                        filePath,
                        ex.GetType().Name,
                        delay.TotalMilliseconds);
                }

                await Task.Delay(delay);
            }
        }

        // All attempts failed - throw structured exception
        var message = string.Format("Failed after {0} attempts to perform file system operation on '{1}'. Last error: {2}",
            _maxAttempts, filePath, lastException?.Message ?? "unknown");
        throw new FileSystemException(message, lastException);
    }
}
