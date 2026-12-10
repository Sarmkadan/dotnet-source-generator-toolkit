#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System;
using System.IO;
using DotNetSourceGeneratorToolkit.Caching;
using Xunit;

namespace DotNetSourceGeneratorToolkit.Tests
{
    public class CacheKeyTests
    {
        [Fact]
        public void ForGenerationResult_DelimiterInEntityName_DoesNotCollideWithSplitName()
        {
            // Arrange
            var joinedInEntity = "A::B";
            var splitAcrossEntityAndType = "A";

            // Act
            var first = CacheKey.ForGenerationResult(joinedInEntity, "C");
            var second = CacheKey.ForGenerationResult(splitAcrossEntityAndType, "B::C");

            // Assert
            Assert.NotEqual(first, second);
        }

        [Fact]
        public void ForGenerationResult_DelimiterInGeneratorType_DoesNotCollideWithSplitName()
        {
            // Arrange
            var joinedInType = "X::Y";

            // Act
            var first = CacheKey.ForGenerationResult("Entity", joinedInType);
            var second = CacheKey.ForGenerationResult("Entity::X", "Y");

            // Assert
            Assert.NotEqual(first, second);
        }

        [Fact]
        public void ForGenerationResult_EscapeCharacterInValue_DoesNotCollideWithEscapedDelimiter()
        {
            // Arrange
            var literalColon = "A:";
            var literalEscapeSequence = "A%3A";

            // Act
            var first = CacheKey.ForGenerationResult(literalColon, "Gen");
            var second = CacheKey.ForGenerationResult(literalEscapeSequence, "Gen");

            // Assert
            Assert.NotEqual(first, second);
        }

        [Fact]
        public void ForEntityAnalysis_IdenticalFileNamesInDifferentFolders_ProduceDifferentKeys()
        {
            // Arrange
            var root = Path.Combine(Path.GetTempPath(), "cachekey-tests");
            var firstPath = Path.Combine(root, "Models", "Customer.cs");
            var secondPath = Path.Combine(root, "Dto", "Customer.cs");
            const string content = "public class Customer { }";

            // Act
            var first = CacheKey.ForEntityAnalysis(firstPath, content);
            var second = CacheKey.ForEntityAnalysis(secondPath, content);

            // Assert
            Assert.NotEqual(first, second);
        }

        [Fact]
        public void ForEntityAnalysis_SameFileAndContent_ProducesSameKey()
        {
            // Arrange
            var path = Path.Combine(Path.GetTempPath(), "cachekey-tests", "Models", "Customer.cs");
            const string content = "public class Customer { }";

            // Act
            var first = CacheKey.ForEntityAnalysis(path, content);
            var second = CacheKey.ForEntityAnalysis(path, content);

            // Assert
            Assert.Equal(first, second);
        }

        [Fact]
        public void ForEntityAnalysis_ChangedContent_ProducesDifferentKey()
        {
            // Arrange
            var path = Path.Combine(Path.GetTempPath(), "cachekey-tests", "Models", "Customer.cs");

            // Act
            var before = CacheKey.ForEntityAnalysis(path, "public class Customer { }");
            var after = CacheKey.ForEntityAnalysis(path, "public class Customer { public int Id { get; set; } }");

            // Assert
            Assert.NotEqual(before, after);
        }

        [Fact]
        public void ForConfiguration_ChangedContentSamePath_ProducesDifferentKey()
        {
            // Arrange
            const string configPath = "/repo/generator.json";
            const string original = "{ \"format\": \"Json\" }";
            const string edited = "{ \"format\": \"Xml\" }";

            // Act
            var before = CacheKey.ForConfiguration(configPath, original);
            var after = CacheKey.ForConfiguration(configPath, edited);

            // Assert
            Assert.NotEqual(before, after);
        }

        [Fact]
        public void ForConfiguration_SameContentSamePath_ProducesSameKey()
        {
            // Arrange
            const string configPath = "/repo/generator.json";
            const string content = "{ \"format\": \"Json\" }";

            // Act
            var first = CacheKey.ForConfiguration(configPath, content);
            var second = CacheKey.ForConfiguration(configPath, content);

            // Assert
            Assert.Equal(first, second);
        }

        [Fact]
        public void ForConfiguration_SameContentDifferentPath_ProducesDifferentKey()
        {
            // Arrange
            const string content = "{ \"format\": \"Json\" }";

            // Act
            var first = CacheKey.ForConfiguration("/repo/a/generator.json", content);
            var second = CacheKey.ForConfiguration("/repo/b/generator.json", content);

            // Assert
            Assert.NotEqual(first, second);
        }

        [Fact]
        public void ForConfiguration_PathWithDelimiterAndContentSplitDifferently_ProducesDifferentKey()
        {
            // Arrange
            var first = CacheKey.ForConfiguration("C:", "tail");
            var second = CacheKey.ForConfiguration("C", ":tail");

            // Act & Assert
            Assert.NotEqual(first, second);
        }
    }
}
