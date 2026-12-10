#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace DotNetSourceGeneratorToolkit.Utilities;

/// <summary>
/// Helper utilities for working with file and directory paths safely.
/// Provides path normalization and validation across platforms.
/// </summary>
public static class PathHelper
{
    /// <summary>
    /// Normalize a path for the current platform.
    /// Converts forward slashes to backslashes on Windows.
    /// </summary>
    public static string NormalizePath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return path;

        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
    }

    /// <summary>
    /// Convert absolute path to relative path from a base directory.
    /// </summary>
    public static string? ToRelativePath(string absolutePath, string basePath)
    {
        try
        {
            var fullAbsolute = NormalizePath(absolutePath);
            var fullBase = NormalizePath(basePath);

            return Path.GetRelativePath(fullBase, fullAbsolute);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Check if a path is absolute.
    /// </summary>
    public static bool IsAbsolute(string path)
    {
        return Path.IsPathRooted(path);
    }

    /// <summary>
    /// Determines whether a path is the given directory itself or lies beneath it.
    /// Both paths are normalized with <see cref="Path.GetFullPath(string)"/>, so ".." segments are resolved first.
    /// </summary>
    /// <param name="path">The path to test. A relative path is resolved against the current working directory.</param>
    /// <param name="directoryPath">The directory that should contain <paramref name="path"/>. A relative path is resolved against the current working directory.</param>
    /// <returns>
    /// True when <paramref name="path"/> equals <paramref name="directoryPath"/> or is nested under it.
    /// False for sibling paths that only share a name prefix (for example "/work/out-evil" against "/work/out").
    /// Comparison is case-sensitive on Linux and macOS and case-insensitive on Windows.
    /// </returns>
    /// <exception cref="ArgumentException">Thrown when either argument is null or empty, or when a path is rejected by <see cref="Path.GetFullPath(string)"/>.</exception>
    public static bool IsWithinDirectory(string path, string directoryPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentException.ThrowIfNullOrEmpty(directoryPath);

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        var fullPath = Path.GetFullPath(path);
        var fullDirectory = Path.GetFullPath(directoryPath);

        if (string.Equals(RemoveTrailingSeparator(fullPath), RemoveTrailingSeparator(fullDirectory), comparison))
            return true;

        return fullPath.StartsWith(EnsureTrailingSeparator(fullDirectory), comparison);
    }

    /// <summary>
    /// Get the common parent directory of multiple paths.
    /// </summary>
    public static string? GetCommonPath(params string[] paths)
    {
        if (paths is null || paths.Length == 0)
            return null;

        if (paths.Length == 1)
            return NormalizePath(paths[0]);

        var normalizedPaths = paths.Select(NormalizePath).ToList();
        var parts = normalizedPaths[0].Split(Path.DirectorySeparatorChar);

        for (int i = 0; i < parts.Length; i++)
        {
            var currentPart = parts[i];

            if (!normalizedPaths.Skip(1).All(p =>
            {
                var pathParts = p.Split(Path.DirectorySeparatorChar);
                return pathParts.Length > i && pathParts[i] == currentPart;
            }))
            {
                return string.Join(Path.DirectorySeparatorChar.ToString(),
                    parts.Take(i).ToArray());
            }
        }

        return normalizedPaths[0];
    }

    /// <summary>
    /// Ensure a directory path ends with separator.
    /// </summary>
    public static string EnsureTrailingSeparator(string path)
    {
        if (!path.EndsWith(Path.DirectorySeparatorChar.ToString()))
            return path + Path.DirectorySeparatorChar;

        return path;
    }

    /// <summary>
    /// Remove trailing separator from a path.
    /// </summary>
    public static string RemoveTrailingSeparator(string path)
    {
        return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
}
