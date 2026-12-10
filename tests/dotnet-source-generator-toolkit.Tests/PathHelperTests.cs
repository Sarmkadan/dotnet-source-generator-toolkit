using System;
using System.IO;
using DotNetSourceGeneratorToolkit.Utilities;
using Xunit;

namespace DotNetSourceGeneratorToolkit.Tests
{
    public class PathHelperTests
    {
        [Fact]
        public void NormalizePath_RemovesTrailingSeparator()
        {
            // Arrange
            var pathWithSeparator = Path.Combine("C:", "Temp") + Path.DirectorySeparatorChar;
            var expected = Path.GetFullPath(Path.Combine("C:", "Temp"));

            // Act
            var result = PathHelper.NormalizePath(pathWithSeparator);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void NormalizePath_HandlesForwardSlashOnWindows()
        {
            if (!System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(
                System.Runtime.InteropServices.OSPlatform.Windows))
            {
                // This test is Windows-specific: C:\ drive paths are not meaningful on Linux/macOS
                return;
            }

            // Arrange
            var forwardSlashPath = "C:/Temp/Folder/";
            var expected = Path.GetFullPath("C:\\Temp\\Folder");

            // Act
            var result = PathHelper.NormalizePath(forwardSlashPath);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void ToRelativePath_ReturnsCorrectRelativePath()
        {
            // Arrange
            var basePath = Path.GetFullPath(Path.Combine("C:", "Projects"));
            var absolutePath = Path.GetFullPath(Path.Combine("C:", "Projects", "Solution", "Project.csproj"));
            var expected = Path.GetRelativePath(basePath, absolutePath);

            // Act
            var result = PathHelper.ToRelativePath(absolutePath, basePath);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void IsAbsolute_ReturnsTrueForAbsolutePath()
        {
            // Arrange
            var absolutePath = Path.GetFullPath("C:\\Temp");

            // Act
            var result = PathHelper.IsAbsolute(absolutePath);

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void IsAbsolute_ReturnsFalseForRelativePath()
        {
            // Arrange
            var relativePath = "Temp\\Folder";

            // Act
            var result = PathHelper.IsAbsolute(relativePath);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void GetCommonPath_ReturnsCommonRoot()
        {
            // Arrange
            var path1 = Path.GetFullPath(Path.Combine("C:", "Projects", "SolutionA"));
            var path2 = Path.GetFullPath(Path.Combine("C:", "Projects", "SolutionB"));
            var expected = Path.GetFullPath(Path.Combine("C:", "Projects"));

            // Act
            var result = PathHelper.GetCommonPath(path1, path2);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void EnsureTrailingSeparator_AddsSeparatorIfMissing()
        {
            // Arrange
            var path = Path.GetFullPath(Path.Combine("C:", "Temp"));
            var expected = path + Path.DirectorySeparatorChar;

            // Act
            var result = PathHelper.EnsureTrailingSeparator(path);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void EnsureTrailingSeparator_DoesNotDuplicateSeparator()
        {
            // Arrange
            var path = Path.GetFullPath(Path.Combine("C:", "Temp")) + Path.DirectorySeparatorChar;
            var expected = path;

            // Act
            var result = PathHelper.EnsureTrailingSeparator(path);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void RemoveTrailingSeparator_RemovesSeparator()
        {
            // Arrange
            var path = Path.GetFullPath(Path.Combine("C:", "Temp")) + Path.DirectorySeparatorChar;
            var expected = Path.GetFullPath(Path.Combine("C:", "Temp"));

            // Act
            var result = PathHelper.RemoveTrailingSeparator(path);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void RemoveTrailingSeparator_DoesNotAffectNonTrailing()
        {
            // Arrange
            var path = Path.GetFullPath(Path.Combine("C:", "Temp"));
            var expected = path;

            // Act
            var result = PathHelper.RemoveTrailingSeparator(path);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void IsWithinDirectory_PathEqualToDirectory_ReturnsTrue()
        {
            // Arrange
            var baseDir = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "pathhelper-tests", "out"));

            // Act
            var result = PathHelper.IsWithinDirectory(baseDir, baseDir + Path.DirectorySeparatorChar);

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void IsWithinDirectory_NestedPath_ReturnsTrue()
        {
            // Arrange
            var baseDir = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "pathhelper-tests", "out"));
            var nested = Path.Combine(baseDir, "sub", "deep", "file.cs");

            // Act
            var result = PathHelper.IsWithinDirectory(nested, baseDir);

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void IsWithinDirectory_SiblingSharingPrefix_ReturnsFalse()
        {
            // Arrange
            var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "pathhelper-tests"));
            var baseDir = Path.Combine(root, "out");
            var sibling = Path.Combine(root, "out-evil", "x.cs");

            // Act
            var result = PathHelper.IsWithinDirectory(sibling, baseDir);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void IsWithinDirectory_ParentTraversalEscape_ReturnsFalse()
        {
            // Arrange
            var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "pathhelper-tests"));
            var baseDir = Path.Combine(root, "out");
            var escaping = Path.Combine(baseDir, "..", "x.cs");

            // Act
            var result = PathHelper.IsWithinDirectory(escaping, baseDir);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void IsWithinDirectory_DifferentCase_MatchesOnlyOnWindows()
        {
            // Arrange
            var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "pathhelper-tests"));
            var baseDir = Path.Combine(root, "out");
            var upperCase = Path.Combine(root, "OUT", "x.cs");

            // Act
            var result = PathHelper.IsWithinDirectory(upperCase, baseDir);

            // Assert
            Assert.Equal(OperatingSystem.IsWindows(), result);
        }
    }
}
