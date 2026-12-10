#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Text;

namespace DotNetSourceGeneratorToolkit.Caching;

/// <summary>
/// Generates consistent cache keys for generation results and analysis data.
/// Ensures same inputs always produce the same key.
/// </summary>
public static class CacheKey
{
    private const string Delimiter = "::";

    /// <summary>
    /// Generate cache key for entity analysis results.
    /// </summary>
    public static string ForEntityAnalysis(string filePath, string content)
    {
        var hash = ComputeHash(content);
        var fullPath = Escape(Path.GetFullPath(filePath));
        return $"analysis{Delimiter}{fullPath}{Delimiter}{hash}";
    }

    /// <summary>
    /// Generate cache key for generation result.
    /// </summary>
    public static string ForGenerationResult(string entityName, string generatorType)
    {
        return $"generated{Delimiter}{Escape(entityName)}{Delimiter}{Escape(generatorType)}";
    }

    /// <summary>
    /// Generate cache key for project metadata.
    /// </summary>
    public static string ForProjectMetadata(string projectPath)
    {
        var normalizedPath = Path.GetFullPath(projectPath);
        return $"project{Delimiter}{normalizedPath}";
    }

    /// <summary>
    /// Generate cache key for configuration from its path only. The key does not change when the file's
    /// contents change, so use <see cref="ForConfiguration(string, string)"/> to get invalidation on edits.
    /// </summary>
    [Obsolete("Hashes the path only and does not invalidate on content changes. Use ForConfiguration(configPath, content).")]
    public static string ForConfiguration(string configPath)
    {
        var hash = ComputeHash(configPath);
        return $"config{Delimiter}{hash}";
    }

    /// <summary>
    /// Generate cache key for configuration from its path and current contents.
    /// A different path or different content produces a different key.
    /// </summary>
    public static string ForConfiguration(string configPath, string content)
    {
        var hash = ComputeHash($"{Escape(configPath)}{Delimiter}{content}");
        return $"config{Delimiter}{hash}";
    }

    /// <summary>
    /// Escapes '%' and ':' so that a component can never contain the key delimiter.
    /// </summary>
    private static string Escape(string value)
    {
        return value.Replace("%", "%25", StringComparison.Ordinal).Replace(":", "%3A", StringComparison.Ordinal);
    }

    /// <summary>
    /// Compute SHA256 hash of content for cache invalidation.
    /// </summary>
    private static string ComputeHash(string content)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(hash)[..16]; // Use first 16 chars for readability
    }
}
