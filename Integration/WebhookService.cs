#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace DotNetSourceGeneratorToolkit.Integration;

/// <summary>
/// Manages webhook registrations and asynchronously notifies subscribers of events.
/// In-memory storage suitable for single-session use; extend with persistent storage for production.
/// </summary>
public sealed class WebhookService : IWebhookService
{
    private readonly ConcurrentDictionary<string, WebhookRegistration> _webhooks = new();
    private readonly IHttpClientService _httpClient;
    private readonly ILogger<WebhookService> _logger;

    public WebhookService(IHttpClientService httpClient, ILogger<WebhookService> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/>, <paramref name="url"/> or <paramref name="events"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> or <paramref name="url"/> is empty, or when <paramref name="url"/> is not an absolute http or https URI.</exception>
    public Task<string> RegisterWebhookAsync(string name, string url, WebhookEventType[] events)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(url);
        ArgumentNullException.ThrowIfNull(events);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("Webhook URL must be an absolute http or https URI.", nameof(url));
        }

        var id = Guid.NewGuid().ToString();
        var webhook = new WebhookRegistration
        {
            Id = id,
            Name = name,
            Url = url,
            Events = events,
            CreatedAt = DateTime.UtcNow,
        };

        _webhooks[id] = webhook;

        _logger.LogInformation(
            "Webhook registered: {Name} ({Id}) for events: {Events}",
            name,
            id,
            string.Join(", ", events));

        return Task.FromResult(id);
    }

    public Task UnregisterWebhookAsync(string webhookId)
    {
        if (_webhooks.TryRemove(webhookId, out _))
        {
            _logger.LogInformation("Webhook unregistered: {WebhookId}", webhookId);
        }
        else
        {
            _logger.LogWarning("Webhook not found: {WebhookId}", webhookId);
        }

        return Task.CompletedTask;
    }

    public async Task<int> NotifyAsync(WebhookEventType eventType, object payload)
    {
        var applicableWebhooks = _webhooks.Values
            .Where(w => w.Events.Contains(eventType))
            .ToArray();

        if (applicableWebhooks.Length == 0)
        {
            _logger.LogDebug("No webhooks registered for event: {EventType}", eventType);
            return 0;
        }

        var notifyTasks = applicableWebhooks.Select(webhook => NotifyWebhookAsync(webhook, eventType, payload));
        var results = await Task.WhenAll(notifyTasks);

        return results.Count(success => success);
    }

    public Task<IEnumerable<WebhookRegistration>> GetWebhooksAsync()
    {
        return Task.FromResult<IEnumerable<WebhookRegistration>>(_webhooks.Values.ToList());
    }

    private async Task<bool> NotifyWebhookAsync(WebhookRegistration webhook, WebhookEventType eventType, object payload)
    {
        try
        {
            var envelope = new WebhookPayload
            {
                EventType = eventType,
                Timestamp = DateTime.UtcNow,
                Data = payload,
            };

            await _httpClient.PostAsync<WebhookPayload, object>(webhook.Url, envelope);

            lock (webhook)
            {
                webhook.LastTriggeredAt = DateTime.UtcNow;
            }

            webhook.ResetFailureCount();

            _logger.LogInformation(
                "Webhook {Name} ({Id}) notified for event {EventType}",
                webhook.Name,
                webhook.Id,
                eventType);

            return true;
        }
        catch (Exception ex)
        {
            var failureCount = webhook.RecordFailure();

            _logger.LogWarning(
                ex,
                "Webhook {Name} ({Id}) notification failed for event {EventType}. Failures: {Count}",
                webhook.Name,
                webhook.Id,
                eventType,
                failureCount);

            return false;
        }
    }

    public sealed class WebhookPayload
    {
        private const string EventTypePropertyName = "eventType";
        private const string TimestampPropertyName = "timestamp";
        private const string DataPropertyName = "data";

        [JsonPropertyName(EventTypePropertyName)]
        public WebhookEventType EventType { get; set; }

        [JsonPropertyName(TimestampPropertyName)]
        public DateTime Timestamp { get; set; }

        [JsonPropertyName(DataPropertyName)]
        public object? Data { get; set; }
    }
}
