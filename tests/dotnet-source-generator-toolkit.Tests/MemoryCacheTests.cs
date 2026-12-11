#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System;
using DotNetSourceGeneratorToolkit.Caching;
using Xunit;

namespace DotNetSourceGeneratorToolkit.Tests
{
    public class MemoryCacheTests
    {
        [Fact]
        public void TryGet_EntryPastExpiration_ReturnsMiss()
        {
            // Arrange
            var clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
            var cache = new MemoryCache(timeProvider: clock);
            cache.Set("key", 1, TimeSpan.FromMinutes(5));

            // Act
            clock.Advance(TimeSpan.FromMinutes(4));
            var beforeExpiry = cache.TryGet<int>("key", out _);
            clock.Advance(TimeSpan.FromMinutes(2));
            var afterExpiry = cache.TryGet<int>("key", out var value);

            // Assert
            Assert.True(beforeExpiry);
            Assert.False(afterExpiry);
            Assert.Equal(default, value);
            Assert.False(cache.Contains("key"));
        }

        [Fact]
        public void Set_ExpiredEntryPurgedBeforeEviction_KeepsLiveEntry()
        {
            // Arrange
            var clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
            var cache = new MemoryCache(maxEntries: 2, timeProvider: clock);
            cache.Set("live", 1, TimeSpan.FromHours(1));
            cache.Set("expiring", 2, TimeSpan.FromMinutes(1));
            clock.Advance(TimeSpan.FromMinutes(2));

            // Act
            cache.Set("new", 3, TimeSpan.FromHours(1));

            // Assert
            Assert.True(cache.Contains("live"));
            Assert.True(cache.Contains("new"));
            Assert.False(cache.Contains("expiring"));
        }

        [Fact]
        public void Set_ExceedsMaxEntries_EvictsLeastRecentlyUsed()
        {
            // Arrange
            var cache = new MemoryCache(maxEntries: 2);
            cache.Set("a", 1);
            cache.Set("b", 2);

            // Act
            cache.Set("c", 3);

            // Assert
            Assert.False(cache.Contains("a"));
            Assert.True(cache.Contains("b"));
            Assert.True(cache.Contains("c"));
            Assert.Equal(2, cache.GetStatistics().EntryCount);
        }

        [Fact]
        public void TryGet_TouchesEntry_ProtectsItFromEviction()
        {
            // Arrange
            var cache = new MemoryCache(maxEntries: 2);
            cache.Set("a", 1);
            cache.Set("b", 2);
            cache.TryGet<int>("a", out _);

            // Act
            cache.Set("c", 3);

            // Assert
            Assert.True(cache.Contains("a"));
            Assert.False(cache.Contains("b"));
            Assert.True(cache.Contains("c"));
        }

        [Fact]
        public void Set_ExistingKey_UpdatesValueWithoutEvicting()
        {
            // Arrange
            var cache = new MemoryCache(maxEntries: 2);
            cache.Set("a", 1);
            cache.Set("b", 2);

            // Act
            cache.Set("a", 10);

            // Assert
            Assert.True(cache.TryGet<int>("a", out var value));
            Assert.Equal(10, value);
            Assert.True(cache.Contains("b"));
            Assert.Equal(2, cache.GetStatistics().EntryCount);
        }

        [Fact]
        public void TryGet_TypeMismatch_ReturnsMissAndKeepsEntry()
        {
            // Arrange
            var cache = new MemoryCache();
            cache.Set("key", 42);

            // Act
            var wrongType = cache.TryGet<string>("key", out var text);
            var rightType = cache.TryGet<int>("key", out var number);

            // Assert
            Assert.False(wrongType);
            Assert.Null(text);
            Assert.True(rightType);
            Assert.Equal(42, number);

            var stats = cache.GetStatistics();
            Assert.Equal(1, stats.HitCount);
            Assert.Equal(1, stats.MissCount);
        }

        [Fact]
        public void TryGet_HitsAndMisses_AreCounted()
        {
            // Arrange
            var cache = new MemoryCache();
            cache.Set("key", "value");

            // Act
            cache.TryGet<string>("key", out _);
            cache.TryGet<string>("key", out _);
            cache.TryGet<string>("missing", out _);

            // Assert
            var stats = cache.GetStatistics();
            Assert.Equal(2, stats.HitCount);
            Assert.Equal(1, stats.MissCount);
            Assert.Equal(2.0 / 3.0, stats.HitRate, precision: 10);
        }

        [Fact]
        public void Clear_RemovesEntriesAndResetsStatistics()
        {
            // Arrange
            var cache = new MemoryCache();
            cache.Set("key", "value");
            cache.TryGet<string>("key", out _);
            cache.TryGet<string>("missing", out _);

            // Act
            cache.Clear();

            // Assert
            var stats = cache.GetStatistics();
            Assert.Equal(0, stats.EntryCount);
            Assert.Equal(0, stats.HitCount);
            Assert.Equal(0, stats.MissCount);
            Assert.False(cache.Contains("key"));
        }

        [Fact]
        public void Constructor_MaxEntriesBelowOne_Throws()
        {
            // Arrange & Act & Assert
            Assert.Throws<ArgumentOutOfRangeException>(() => new MemoryCache(maxEntries: 0));
        }

        private sealed class ManualTimeProvider : TimeProvider
        {
            private DateTimeOffset _now;

            public ManualTimeProvider(DateTimeOffset start)
            {
                _now = start;
            }

            public override DateTimeOffset GetUtcNow() => _now;

            public void Advance(TimeSpan by)
            {
                _now = _now.Add(by);
            }
        }
    }
}
