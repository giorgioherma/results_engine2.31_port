namespace RttiDiffAnalyzer.Cli;

public static class CliOptionsParser
{
    private static readonly HashSet<string> ValueOptions = new(StringComparer.Ordinal)
    {
        "--old", "--new", "--old-label", "--new-label", "--output", "--format",
    };

    private static readonly HashSet<string> FlagOptions = new(StringComparer.Ordinal)
    {
        "--open", "--fail-on-breaking", "--overwrite", "--help", "--version",
    };

    public static CliParseResult Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Any(argument => argument == "--guided"))
        {
            return args.Count == 1
                ? CliParseResult.Success(CliOptions.Informational(false, false, true))
                : CliParseResult.Failure("Option '--guided' cannot be combined with other arguments.");
        }
        if (args.Count == 1 && args[0] == "--help") return CliParseResult.Success(CliOptions.Informational(true, false));
        if (args.Count == 1 && args[0] == "--version") return CliParseResult.Success(CliOptions.Informational(false, true));
        if (args.Count == 0) return CliParseResult.Failure("No command was specified.");
        if (args[0] == "context") return ParseContext(args);
        if (args[0] != "compare") return CliParseResult.Failure($"Unknown command '{args[0]}'. Expected 'compare' or 'context'.");

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var flags = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 1; index < args.Count; index++)
        {
            var option = args[index];
            if (!ValueOptions.Contains(option) && !FlagOptions.Contains(option))
            {
                return CliParseResult.Failure($"Unknown option '{option}'.");
            }
            if (values.ContainsKey(option) || flags.Contains(option))
            {
                return CliParseResult.Failure($"Option '{option}' was specified more than once.");
            }

            if (ValueOptions.Contains(option))
            {
                if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    return CliParseResult.Failure($"Option '{option}' requires a value.");
                }
                values.Add(option, args[++index]);
            }
            else
            {
                flags.Add(option);
            }
        }

        if (flags.Contains("--help")) return CliParseResult.Success(CliOptions.Informational(true, false));
        if (flags.Contains("--version")) return CliParseResult.Success(CliOptions.Informational(false, true));
        foreach (var required in new[] { "--old", "--new", "--output" })
        {
            if (!values.ContainsKey(required)) return CliParseResult.Failure($"Missing required option '{required}'.");
            if (string.IsNullOrWhiteSpace(values[required]))
            {
                return CliParseResult.Failure($"Option '{required}' requires a non-empty value.");
            }
        }

        var formatValue = values.GetValueOrDefault("--format", "all");
        var format = formatValue switch
        {
            "all" => CliReportFormat.All,
            "json" => CliReportFormat.Json,
            "markdown" => CliReportFormat.Markdown,
            "html" => CliReportFormat.Html,
            _ => (CliReportFormat?)null,
        };
        if (format is null)
        {
            return CliParseResult.Failure($"Invalid value for '--format': '{formatValue}'. Expected all, json, markdown, or html.");
        }
        if (flags.Contains("--open") && format is not (CliReportFormat.All or CliReportFormat.Html))
        {
            return CliParseResult.Failure("Option '--open' requires '--format all' or '--format html'.");
        }

        return CliParseResult.Success(new CliOptions(
            values["--old"], values["--new"],
            values.GetValueOrDefault("--old-label"), values.GetValueOrDefault("--new-label"),
            values["--output"], format.Value, flags.Contains("--open"),
            flags.Contains("--fail-on-breaking"), flags.Contains("--overwrite"), false, false, false));
    }

    private static CliParseResult ParseContext(IReadOnlyList<string> args)
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal) { "--report", "--change", "--output" };
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 1; index < args.Count; index++)
        {
            var option = args[index];
            if (!allowed.Contains(option)) return CliParseResult.Failure($"Unknown option '{option}'.");
            if (values.ContainsKey(option)) return CliParseResult.Failure($"Option '{option}' was specified more than once.");
            if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
                return CliParseResult.Failure($"Option '{option}' requires a value.");
            values.Add(option, args[++index]);
        }

        foreach (var required in new[] { "--report", "--change", "--output" })
        {
            if (!values.ContainsKey(required)) return CliParseResult.Failure($"Missing required option '{required}'.");
            if (string.IsNullOrWhiteSpace(values[required]))
                return CliParseResult.Failure($"Option '{required}' requires a non-empty value.");
        }

        return CliParseResult.Success(new ContextCliOptions(values["--report"], values["--change"], values["--output"]));
    }
}
