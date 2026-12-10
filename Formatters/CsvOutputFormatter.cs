#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Globalization;
using System.Text;

namespace DotNetSourceGeneratorToolkit.Formatters;

/// <summary>
/// Formats generation results as CSV for import into spreadsheets and data analysis tools.
/// Handles proper escaping of values containing special characters.
/// </summary>
public sealed class CsvOutputFormatter : IOutputFormatter
{
    private const string Delimiter = ",";
    private const string Quote = "\"";
    private const string EscapedQuote = "\"\"";
    private const string NewLine = "\r\n";
    private const string FormulaPrefix = "'";
    private static readonly char[] LineBreakCharacters = ['\r', '\n'];
    private static readonly char[] FormulaTriggerCharacters = ['=', '+', '-', '@', '\t', '\r'];

    private const string EntityNameColumn = "EntityName";
    private const string GeneratorTypeColumn = "GeneratorType";
    private const string StatusColumn = "Status";
    private const string OutputFilePathColumn = "OutputFilePath";
    private const string CodeLengthColumn = "CodeLength";
    private const string ExecutionTimeMsColumn = "ExecutionTimeMs";
    private const string ErrorMessageColumn = "ErrorMessage";

    private static readonly string Header = string.Join(
        Delimiter,
        EntityNameColumn,
        GeneratorTypeColumn,
        StatusColumn,
        OutputFilePathColumn,
        CodeLengthColumn,
        ExecutionTimeMsColumn,
        ErrorMessageColumn);

    public string FileExtension => ".csv";
    public string FormatName => "CSV";

    public string Format(IEnumerable<Domain.GenerationResult> results)
    {
        var sb = new StringBuilder();

        // Write header
        sb.Append(Header).Append(NewLine);

        // Write data rows
        foreach (var result in results)
        {
            var row = new[]
            {
                EscapeCsvField(result.EntityName),
                EscapeCsvField(result.GeneratorType.ToString()),
                EscapeCsvField(result.Status.ToString()),
                EscapeCsvField(result.OutputFilePath ?? string.Empty),
                result.GeneratedCode?.Length.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                result.ExecutionTimeMs.ToString(CultureInfo.InvariantCulture),
                EscapeCsvField(result.ErrorMessage ?? string.Empty),
            };

            sb.Append(string.Join(Delimiter, row)).Append(NewLine);
        }

        return sb.ToString();
    }

    public async Task FormatToFileAsync(IEnumerable<Domain.GenerationResult> results, string filePath)
    {
        var csv = Format(results);
        await File.WriteAllTextAsync(filePath, csv, Encoding.UTF8);
    }

    /// <summary>
    /// Escape CSV field value by wrapping in quotes if needed.
    /// Handles commas, quotes, and CR/LF per RFC 4180. A field starting with a formula
    /// trigger ('=', '+', '-', '@', tab, CR) gets a leading apostrophe inside the quotes
    /// so spreadsheets display it as text instead of evaluating it.
    /// </summary>
    private static string EscapeCsvField(string field)
    {
        if (string.IsNullOrEmpty(field))
            return string.Empty;

        var isFormulaRisk = Array.IndexOf(FormulaTriggerCharacters, field[0]) >= 0;
        var value = isFormulaRisk ? FormulaPrefix + field : field;
        var needsQuotes = isFormulaRisk
            || value.Contains(Delimiter)
            || value.Contains(Quote)
            || value.IndexOfAny(LineBreakCharacters) >= 0;

        if (needsQuotes)
        {
            return $"{Quote}{value.Replace(Quote, EscapedQuote)}{Quote}";
        }

        return value;
    }
}
