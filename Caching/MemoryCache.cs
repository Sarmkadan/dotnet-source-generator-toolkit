#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace DotNetSourceGeneratorToolkit.Caching;

/// <summary>
/// In-memory implementation of cache with automatic expiration support and a bounded size.
/// When the entry limit is exceeded, the least recently used entry is evicted.
/// Thread-safe for concurrent access from multiple generation tasks.
/// </summary>
public sealed class MemoryCache : ICache
{
    // Default expiration: 1 hour
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromHours(1);

    // Expired entries are purged on Set at most once per this interval
    private static readonly TimeSpan PurgeInterval = TimeSpan.FromMinutes(1);

    private readonly Dictionary<string, LinkedListNode<CacheEntry>> _index = new();
    // Most recently used entry is at the front, least recently used at the back
    private readonly LinkedList<CacheEntry> _lruOrder = new();
    private readonly object _lock = new();
    private readonly int _maxEntries;
    private readonly TimeProvider _timeProvider;
    private DateTimeOffset _lastPurge;
    private int _hitCount = 0;
    private int _missCount = 0;

    /// <summary>
    /// Creates a new in-memory cache.
    /// </summary>
    /// <param name="maxEntries">Maximum number of entries kept. Inserting beyond this evicts the least recently used entry. Must be at least 1.</param>
    /// <param name="timeProvider">Clock used to evaluate expiration. Defaults to <see cref="TimeProvider.System"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxEntries"/> is less than 1.</exception>
    public MemoryCache(int maxEntries = 10_000, TimeProvider? timeProvider = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxEntries, 1);

        _maxEntries = maxEntries;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _lastPurge = _timeProvider.GetUtcNow();
    }

    public bool TryGet<T>(string key, out T? value)
    {
        lock (_lock)
        {
            if (_index.TryGetValue(key, out var node))
            {
                // Check if entry has expired
                if (IsExpired(node.Value, _timeProvider.GetUtcNow()))
                {
                    RemoveNode(node);
                    value = default;
                    _missCount++;
                    return false;
                }

                // An entry stored under a different type is reported as a miss and left in place
                if (node.Value.Value is T typed)
                {
                    MoveToFront(node);
                    _hitCount++;
                    value = typed;
                    return true;
                }

                _missCount++;
                value = default;
                return false;
            }

            _missCount++;
            value = default;
            return false;
        }
    }

    public void Set<T>(string key, T value, TimeSpan? expiration = null)
    {
        if (value is null)
            throw new ArgumentNullException(nameof(value));

        lock (_lock)
        {
            var now = _timeProvider.GetUtcNow();
            var expiresAt = expiration.HasValue
                ? now.Add(expiration.Value)
                : now.Add(DefaultExpiration);

            var entry = new CacheEntry
            {
                Key = key,
                Value = value,
                ExpiresAt = expiresAt,
                CreatedAt = now,
            };

            if (_index.TryGetValue(key, out var existing))
            {
                existing.Value = entry;
                MoveToFront(existing);
            }
            else
            {
                _index[key] = _lruOrder.AddFirst(entry);
            }

            if (now - _lastPurge >= PurgeInterval)
            {
                PurgeExpired(now);
                _lastPurge = now;
            }

            while (_index.Count > _maxEntries)
            {
                RemoveNode(_lruOrder.Last!);
            }
        }
    }

    public bool Contains(string key)
    {
        lock (_lock)
        {
            if (!_index.TryGetValue(key, out var node))
                return false;

            // Check expiration
            if (IsExpired(node.Value, _timeProvider.GetUtcNow()))
            {
                RemoveNode(node);
                return false;
            }

            return true;
        }
    }

    public bool Remove(string key)
    {
        lock (_lock)
        {
            if (!_index.TryGetValue(key, out var node))
                return false;

            RemoveNode(node);
            return true;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _index.Clear();
            _lruOrder.Clear();
            _hitCount = 0;
            _missCount = 0;
        }
    }

    public CacheStatistics GetStatistics()
    {
        lock (_lock)
        {
            // Remove expired entries before calculating stats
            PurgeExpired(_timeProvider.GetUtcNow());

            // Estimate approximate size (naive calculation)
            var sizeBytes = _lruOrder.Sum(e =>
                (e.Key.Length * 2) + // UTF-16
                (e.Value?.ToString()?.Length * 2 ?? 0) + // Value size estimate
                40); // Overhead per entry

            return new CacheStatistics
            {
                EntryCount = _index.Count,
                HitCount = _hitCount,
                MissCount = _missCount,
                ApproximateSizeBytes = sizeBytes,
            };
        }
    }

    private static bool IsExpired(CacheEntry entry, DateTimeOffset now)
    {
        return entry.ExpiresAt.HasValue && now > entry.ExpiresAt.Value;
    }

    // Must be called under _lock
    private void MoveToFront(LinkedListNode<CacheEntry> node)
    {
        _lruOrder.Remove(node);
        _lruOrder.AddFirst(node);
    }

    // Must be called under _lock
    private void RemoveNode(LinkedListNode<CacheEntry> node)
    {
        _index.Remove(node.Value.Key);
        _lruOrder.Remove(node);
    }

    // Must be called under _lock
    private void PurgeExpired(DateTimeOffset now)
    {
        var node = _lruOrder.First;
        while (node is not null)
        {
            var next = node.Next;
            if (IsExpired(node.Value, now))
                RemoveNode(node);

            node = next;
        }
    }

    private class CacheEntry
    {
        public string Key { get; set; } = string.Empty;
        public object? Value { get; set; }
        public DateTimeOffset? ExpiresAt { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
    }
}
