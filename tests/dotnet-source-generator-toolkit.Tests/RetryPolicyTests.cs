#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System;
using System.IO;
using System.Threading.Tasks;
using DotNetSourceGeneratorToolkit.Exceptions;
using DotNetSourceGeneratorToolkit.Infrastructure;
using Xunit;

namespace DotNetSourceGeneratorToolkit.Tests;

/// <summary>
/// Contains unit tests for the <see cref="RetryPolicy"/> class.
/// Covers retry of transient errors, immediate failure on permanent errors,
/// exhaustion of attempts, and the backoff delay ranges.
/// </summary>
public class RetryPolicyTests
{
    [Fact]
    public async Task ExecuteAsync_TransientIOExceptionThenSuccess_RetriesAndReturnsValue()
    {
        // Arrange
        var policy = new RetryPolicy(enableLogging: false);
        var calls = 0;

        // Act
        var result = await policy.ExecuteAsync(() =>
        {
            calls++;
            if (calls == 1)
            {
                throw new IOException("sharing violation");
            }

            return Task.FromResult("ok");
        }, "test.txt");

        // Assert
        Assert.Equal("ok", result);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task ExecuteAsync_FileNotFoundException_IsNotRetried()
    {
        // Arrange
        var policy = new RetryPolicy(enableLogging: false);
        var calls = 0;

        // Act
        var ex = await Assert.ThrowsAsync<FileNotFoundException>(() =>
        {
            return policy.ExecuteAsync<string>(() =>
            {
                calls++;
                throw new FileNotFoundException("missing");
            }, "test.txt");
        });

        // Assert
        Assert.Equal("missing", ex.Message);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task ExecuteAsync_AllAttemptsTransient_ThrowsFileSystemExceptionWithLastErrorAsInner()
    {
        // Arrange
        var policy = new RetryPolicy(maxAttempts: 3, enableLogging: false);
        var calls = 0;

        // Act
        var ex = await Assert.ThrowsAsync<FileSystemException>(() =>
        {
            return policy.ExecuteAsync<string>(() =>
            {
                calls++;
                throw new IOException($"attempt {calls}");
            }, "test.txt");
        });

        // Assert
        Assert.Equal(3, calls);
        var inner = Assert.IsType<IOException>(ex.InnerException);
        Assert.Equal("attempt 3", inner.Message);
    }

    [Theory]
    [InlineData(1, 50, 99)]
    [InlineData(2, 150, 199)]
    [InlineData(3, 450, 499)]
    public void GetDelay_WithinDocumentedRange(int attempt, int minMs, int maxMs)
    {
        // Arrange
        var policy = new RetryPolicy(enableLogging: false);

        // Act & Assert
        for (var i = 0; i < 200; i++)
        {
            var delayMs = policy.GetDelay(attempt).TotalMilliseconds;
            Assert.InRange(delayMs, minMs, maxMs);
        }
    }
}
