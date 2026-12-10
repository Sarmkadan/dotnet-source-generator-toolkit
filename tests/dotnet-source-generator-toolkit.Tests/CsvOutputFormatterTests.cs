#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using DotNetSourceGeneratorToolkit.Domain;
using DotNetSourceGeneratorToolkit.Formatters;
using FluentAssertions;
using Xunit;

namespace DotNetSourceGeneratorToolkit.Tests;

/// <summary>
/// Contains unit tests for the <see cref="CsvOutputFormatter"/> class.
/// Covers RFC 4180 quoting, CRLF line endings, spreadsheet formula neutralization,
/// null fields, culture-invariant numbers, and a round-trip record count check.
/// </summary>
public class CsvOutputFormatterTests
{
    private const string Header = "EntityName,GeneratorType,Status,OutputFilePath,CodeLength,ExecutionTimeMs,ErrorMessage";

    [Fact]
    public void Format_FieldWithComma_IsQuoted()
    {
        // Arrange
        var formatter = new CsvOutputFormatter();
        var result = CreateResult(entityName: "Order,Line");

        // Act
        var csv = formatter.Format([result]);

        // Assert
        DataRow(csv).Should().StartWith("\"Order,Line\",");
    }

    [Fact]
    public void Format_FieldWithQuote_IsQuotedAndQuoteIsDoubled()
    {
        // Arrange
        var formatter = new CsvOutputFormatter();
        var result = CreateResult(entityName: "Say \"hi\"");

        // Act
        var csv = formatter.Format([result]);

        // Assert
        DataRow(csv).Should().StartWith("\"Say \"\"hi\"\"\",");
    }

    [Fact]
    public void Format_FieldWithCarriageReturnOnly_IsQuoted()
    {
        // Arrange
        var formatter = new CsvOutputFormatter();
        var result = CreateResult(entityName: "A\rB");

        // Act
        var csv = formatter.Format([result]);

        // Assert
        DataRow(csv).Should().StartWith("\"A\rB\",");
    }

    [Fact]
    public void Format_FieldWithLineFeed_IsQuoted()
    {
        // Arrange
        var formatter = new CsvOutputFormatter();
        var result = CreateResult(entityName: "A\nB");

        // Act
        var csv = formatter.Format([result]);

        // Assert
        csv.Should().Contain("\"A\nB\",");
    }

    [Theory]
    [InlineData("=1+1", "\"'=1+1\"")]
    [InlineData("+cmd", "\"'+cmd\"")]
    [InlineData("-2", "\"'-2\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData("\tTabbed", "\"'\tTabbed\"")]
    [InlineData("\rCarriage", "\"'\rCarriage\"")]
    public void Format_FormulaLeadingCharacter_IsPrefixedWithApostropheInsideQuotes(string value, string expectedField)
    {
        // Arrange
        var formatter = new CsvOutputFormatter();
        var result = CreateResult(entityName: value);

        // Act
        var csv = formatter.Format([result]);

        // Assert
        DataRow(csv).Should().StartWith(expectedField + ",");
    }

    [Fact]
    public void Format_FormulaInErrorMessage_IsNeutralized()
    {
        // Arrange
        var formatter = new CsvOutputFormatter();
        var result = CreateResult();
        result.Errors.Add("=HYPERLINK(\"http://x\")");

        // Act
        var csv = formatter.Format([result]);

        // Assert
        DataRow(csv).Should().EndWith(",\"'=HYPERLINK(\"\"http://x\"\")\"");
    }

    [Fact]
    public void Format_FormulaCharacterNotLeading_IsNotPrefixed()
    {
        // Arrange
        var formatter = new CsvOutputFormatter();
        var result = CreateResult(entityName: "Total=5");

        // Act
        var csv = formatter.Format([result]);

        // Assert
        DataRow(csv).Should().StartWith("Total=5,");
    }

    [Fact]
    public void Format_NullFields_WriteEmptyCells()
    {
        // Arrange
        var formatter = new CsvOutputFormatter();
        var result = CreateResult();
        result.EntityName = null!;
        result.OutputFilePath = null!;

        // Act
        var csv = formatter.Format([result]);

        // Assert
        var fields = ParseRecords(csv)[1];
        fields.Should().HaveCount(7);
        fields[0].Should().BeEmpty();
        fields[3].Should().BeEmpty();
        fields[6].Should().BeEmpty();
    }

    [Fact]
    public void Format_LineEndings_AreCrLfOnly()
    {
        // Arrange
        var formatter = new CsvOutputFormatter();
        var results = new[] { CreateResult(), CreateResult() };

        // Act
        var csv = formatter.Format(results);

        // Assert
        csv.Should().EndWith("\r\n");
        csv.Replace("\r\n", string.Empty).Should().NotContain("\n").And.NotContain("\r");
    }

    [Fact]
    public void Format_NumericColumns_UseInvariantCulture()
    {
        // Arrange
        var formatter = new CsvOutputFormatter();
        var result = CreateResult();
        result.GenerationDurationMs = -5;
        var originalCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");

        try
        {
            // Act
            var csv = formatter.Format([result]);

            // Assert
            ParseRecords(csv)[1][5].Should().Be("-5");
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void Format_RoundTrip_RecordCountEqualsResultsPlusHeader()
    {
        // Arrange
        var formatter = new CsvOutputFormatter();
        var first = CreateResult(entityName: "Order,Line", generatedCode: "class A {}");
        var second = CreateResult(entityName: "=Evil", generatedCode: null);
        second.Errors.Add("first line\r\nsecond \"line\"");
        var third = CreateResult(entityName: "Plain");
        third.Errors.Add("ok");
        var results = new[] { first, second, third };

        // Act
        var csv = formatter.Format(results);
        var records = ParseRecords(csv);

        // Assert
        records.Should().HaveCount(results.Length + 1);
        string.Join(",", records[0]).Should().Be(Header);
        records[1][0].Should().Be("Order,Line");
        records[1][4].Should().Be("10");
        records[2][0].Should().Be("'=Evil");
        records[2][6].Should().Be("first line\r\nsecond \"line\"");
        records[3][0].Should().Be("Plain");
        records[3][6].Should().Be("ok");
    }

    private static GenerationResult CreateResult(string entityName = "Entity", string? generatedCode = "")
    {
        return new GenerationResult
        {
            EntityName = entityName,
            GeneratorType = GeneratorType.Repository,
            Status = GenerationStatus.Completed,
            OutputFilePath = "out/Entity.g.cs",
            GeneratedCode = generatedCode!,
            GenerationDurationMs = 42,
        };
    }

    /// <summary>
    /// Returns the raw text of the single data row in a one-result CSV (header and trailing CRLF removed).
    /// </summary>
    private static string DataRow(string csv)
    {
        var headerEnd = csv.IndexOf("\r\n", StringComparison.Ordinal) + 2;
        return csv.Substring(headerEnd, csv.Length - headerEnd - 2);
    }

    /// <summary>
    /// Minimal RFC 4180 parser used to verify the formatter output round-trips.
    /// </summary>
    private static List<List<string>> ParseRecords(string csv)
    {
        var records = new List<List<string>>();
        var record = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < csv.Length; i++)
        {
            var c = csv[i];

            if (inQuotes)
            {
                if (c != '"')
                {
                    field.Append(c);
                }
                else if (i + 1 < csv.Length && csv[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = false;
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                record.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n')
            {
                record.Add(field.ToString());
                field.Clear();
                records.Add(record);
                record = new List<string>();
                i++;
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || record.Count > 0)
        {
            record.Add(field.ToString());
            records.Add(record);
        }

        return records;
    }
}
