#nullable enable

// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace DotNetSourceGeneratorToolkit.CLI;

/// <summary>
/// Parses command-line arguments into CliOptions using a simple but robust approach.
/// Supports both long-form (--option value) and short-form (-o value) arguments.
/// </summary>
public sealed class CliArgumentParser : ICliArgumentParser
{
    private const string Version = "1.0.0";
    private const string ProjectName = ".NET Source Generator Toolkit";

    public CliOptions Parse(string[] args)
    {
        var options = new CliOptions();
        var projectPathGiven = false;

        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];

            // Handle flags
            if (arg == "-h" || arg == "--help")
            {
                options.ShowHelp = true;
            }
            else if (arg == "-v" || arg == "--version")
            {
                options.ShowVersion = true;
            }
            else if (arg == "--verbose")
            {
                options.Verbose = true;
            }
            else if (arg == "--dry-run")
            {
                options.DryRun = true;
            }
            else if (arg == "--validate-only")
            {
                options.ValidateOnly = true;
            }
            else if (arg == "--stats")
            {
                options.Stats = true;
            }
            else if (arg == "--generate-dtos")
            {
                options.GenerateDtos = true;
            }
            else if (arg == "--no-recursive")
            {
                options.Recursive = false;
            }

            // Handle options with values
            else if (arg == "-p" || arg == "--path")
            {
                if (NextValue() is { } path)
                {
                    options.ProjectPath = path;
                    projectPathGiven = true;
                }
            }
            else if (arg == "-o" || arg == "--output")
            {
                if (NextValue() is { } output)
                {
                    options.OutputPath = output;
                }
            }
            else if (arg == "-f" || arg == "--format")
            {
                if (NextValue() is { } format)
                {
                    options.OutputFormat = format;
                }
            }
            else if (arg == "--generators")
            {
                if (NextValue() is { } generatorList)
                {
                    var generators = generatorList.Split(',', StringSplitOptions.TrimEntries);
                    options.GeneratorTypes.AddRange(generators);
                }
            }
            else if (arg == "-n" || arg == "--namespace")
            {
                if (NextValue() is { } ns)
                {
                    options.NamespaceOverride = ns;
                }
            }
            else if (arg == "-c" || arg == "--config")
            {
                if (NextValue() is { } configFile)
                {
                    options.ConfigFile = configFile;
                }
            }
            else if (arg == "--parallelism")
            {
                if (NextValue() is { } parallelism)
                {
                    if (int.TryParse(parallelism, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var degree))
                    {
                        options.DegreeOfParallelism = Math.Max(1, degree);
                    }
                    else
                    {
                        options.ParseErrors.Add($"Invalid integer for --parallelism: '{parallelism}'");
                    }
                }
            }

            // Any other dash-prefixed token is a typo or unsupported option
            else if (arg.StartsWith("-"))
            {
                options.ParseErrors.Add($"Unknown option '{arg}'");
            }

            // Positional argument: project path
            else if (!projectPathGiven)
            {
                options.ProjectPath = arg;
                projectPathGiven = true;
            }
            else
            {
                options.ParseErrors.Add($"Unexpected argument '{arg}'");
            }

            // Consumes the token after the current option. Records an error and returns null when there is none.
            string? NextValue()
            {
                if (i + 1 < args.Length)
                {
                    return args[++i];
                }

                options.ParseErrors.Add($"Option '{arg}' requires a value");
                return null;
            }
        }

        return options;
    }

    public string GetHelpMessage()
    {
        return @"
╔════════════════════════════════════════════════════════════════════════════╗
║                  .NET Source Generator Toolkit - Help                       ║
╚════════════════════════════════════════════════════════════════════════════╝

USAGE:
    dotnet-source-generator-toolkit [options] [project-path]

ARGUMENTS:
    [project-path]              Path to .NET project (default: current directory)

OPTIONS:
    -h, --help                  Show this help message
    -v, --version               Show version information
    -p, --path <path>           Project path (same as positional argument)
    -o, --output <path>         Output directory for generated files
    -f, --format <format>       Output format: Text, Json, Csv, Xml (default: Text)
    --generators <list>         Comma-separated list of generators to run
                                (Repository, Mapper, Validator, Serializer)
    -n, --namespace <namespace> Override namespace for generated code
    -c, --config <file>         Path to configuration file
    --parallelism <number>      Degree of parallelism (default: CPU count)
    --verbose                   Enable verbose logging output
    --dry-run                   Analyze without writing files
    --validate-only             Validate configuration without generation
    --stats                     Display statistics about entities, properties, and generation metrics
    --generate-dtos             Generate DTOs alongside other artifacts
    --no-recursive              Don't search subdirectories

EXAMPLES:
    dotnet-source-generator-toolkit
    dotnet-source-generator-toolkit --path /path/to/project --verbose
    dotnet-source-generator-toolkit --format Json --output ./Generated
    dotnet-source-generator-toolkit --generators Repository,Mapper --dry-run
";
    }

    public string GetVersionInfo()
    {
        return $"{ProjectName} v{Version}";
    }

    public IEnumerable<string> Validate(CliOptions options)
    {
        var errors = new List<string>(options.ParseErrors);

        if (!Directory.Exists(options.ProjectPath))
        {
            errors.Add($"Project path does not exist: {options.ProjectPath}");
        }

        if (!string.IsNullOrEmpty(options.OutputPath) && !Directory.Exists(options.OutputPath))
        {
            // OutputPath will be created if it doesn't exist
            try
            {
                Directory.CreateDirectory(options.OutputPath);
            }
            catch (Exception ex)
            {
                errors.Add($"Cannot create output directory: {ex.Message}");
            }
        }

        var validFormats = new[] { "Text", "Json", "Csv", "Xml" };
        if (!validFormats.Contains(options.OutputFormat, StringComparer.OrdinalIgnoreCase))
        {
            errors.Add($"Invalid output format: {options.OutputFormat}");
        }

        if (options.DegreeOfParallelism < 1)
        {
            errors.Add("Degree of parallelism must be >= 1");
        }

        return errors;
    }
}
