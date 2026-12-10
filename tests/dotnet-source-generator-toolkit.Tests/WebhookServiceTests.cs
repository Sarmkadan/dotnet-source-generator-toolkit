#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using DotNetSourceGeneratorToolkit.Integration;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace DotNetSourceGeneratorToolkit.Tests;

/// <summary>
/// Tests for the WebhookService implementation.
/// Tests cover: event filtering on notify, failure count increment and reset, url validation,
/// and concurrent register/notify calls.
/// </summary>
public sealed class WebhookServiceTests
{
    private const string FirstUrl = "https://example.com/hooks/first";
    private const string SecondUrl = "https://example.com/hooks/second";

    private readonly Mock<IHttpClientService> _httpClient = new();
    private readonly WebhookService _service;

    // Controls which URLs the mocked HTTP client fails on. Read on every call.
    private Func<string, bool> _shouldFail = _ => false;

    public WebhookServiceTests()
    {
        _httpClient
            .Setup(h => h.PostAsync<WebhookService.WebhookPayload, object>(
                It.IsAny<string>(),
                It.IsAny<WebhookService.WebhookPayload>()))
            .Returns((string url, WebhookService.WebhookPayload _) =>
            {
                if (_shouldFail(url))
                {
                    throw new HttpRequestException("simulated failure");
                }

                return Task.FromResult<object?>(null);
            });

        _service = new WebhookService(_httpClient.Object, new Mock<ILogger<WebhookService>>().Object);
    }

    [Fact]
    public async Task NotifyAsync_WithMatchingEventOnly_NotifiesSubscribedWebhooksOnly()
    {
        // Arrange
        await _service.RegisterWebhookAsync("first", FirstUrl, [WebhookEventType.GenerationStarted]);
        await _service.RegisterWebhookAsync("second", SecondUrl, [WebhookEventType.GenerationCompleted]);

        // Act
        var notified = await _service.NotifyAsync(WebhookEventType.GenerationStarted, new { Id = 1 });

        // Assert
        notified.Should().Be(1);
        _httpClient.Verify(
            h => h.PostAsync<WebhookService.WebhookPayload, object>(FirstUrl, It.IsAny<WebhookService.WebhookPayload>()),
            Times.Once);
        _httpClient.Verify(
            h => h.PostAsync<WebhookService.WebhookPayload, object>(SecondUrl, It.IsAny<WebhookService.WebhookPayload>()),
            Times.Never);
    }

    [Fact]
    public async Task NotifyAsync_WhenSendFails_IncrementsFailureCountAndSuccessResetsIt()
    {
        // Arrange
        await _service.RegisterWebhookAsync("first", FirstUrl, [WebhookEventType.GenerationStarted]);
        _shouldFail = _ => true;

        // Act
        var firstNotified = await _service.NotifyAsync(WebhookEventType.GenerationStarted, new { });
        var secondNotified = await _service.NotifyAsync(WebhookEventType.GenerationStarted, new { });

        // Assert
        firstNotified.Should().Be(0);
        secondNotified.Should().Be(0);
        var failing = (await _service.GetWebhooksAsync()).Single();
        failing.FailureCount.Should().Be(2);
        failing.LastTriggeredAt.Should().BeNull();

        // Arrange
        _shouldFail = _ => false;

        // Act
        var recovered = await _service.NotifyAsync(WebhookEventType.GenerationStarted, new { });

        // Assert
        recovered.Should().Be(1);
        var succeeded = (await _service.GetWebhooksAsync()).Single();
        succeeded.FailureCount.Should().Be(0);
        succeeded.LastTriggeredAt.Should().NotBeNull();
    }

    [Theory]
    [InlineData("ftp://example.com/hook")]
    [InlineData("file:///etc/passwd")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/relative/path")]
    [InlineData("example.com/hook")]
    [InlineData("not a url")]
    public async Task RegisterWebhookAsync_WithNonHttpUrl_ThrowsArgumentException(string url)
    {
        // Act
        Func<Task> act = () => _service.RegisterWebhookAsync("hook", url, [WebhookEventType.GenerationStarted]);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>().WithParameterName("url");
        (await _service.GetWebhooksAsync()).Should().BeEmpty();
    }

    [Theory]
    [InlineData("http://example.com/hook")]
    [InlineData("https://example.com/hook")]
    public async Task RegisterWebhookAsync_WithHttpOrHttpsUrl_ReturnsId(string url)
    {
        // Act
        var id = await _service.RegisterWebhookAsync("hook", url, [WebhookEventType.GenerationStarted]);

        // Assert
        id.Should().NotBeNullOrEmpty();
        (await _service.GetWebhooksAsync()).Should().ContainSingle(w => w.Id == id && w.Url == url);
    }

    [Fact]
    public async Task NotifyAsync_WithConcurrentRegistrations_DoesNotThrow()
    {
        // Arrange
        const int count = 50;
        var registrations = Enumerable.Range(0, count)
            .Select(i => Task.Run(async () => await _service.RegisterWebhookAsync(
                $"hook-{i}",
                $"https://example.com/hooks/{i}",
                [WebhookEventType.GenerationStarted])))
            .ToArray();
        var notifications = Enumerable.Range(0, count)
            .Select(_ => Task.Run(async () => await _service.NotifyAsync(WebhookEventType.GenerationStarted, new { })))
            .ToArray();

        // Act
        Func<Task> act = () => Task.WhenAll(registrations.Concat<Task>(notifications));

        // Assert
        await act.Should().NotThrowAsync();
        (await _service.GetWebhooksAsync()).Should().HaveCount(count);
    }
}
