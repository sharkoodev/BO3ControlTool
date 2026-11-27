using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace BO3ControlTool.Services;

public sealed record GscFunctionInfo(
    string Name,
    int Line
);

public sealed record GscDiagnostic(
    string Severity,
    string Message,
    int Line
);

public sealed record GscAnalysisResult(
    string FileName,
    int TotalLines,
    int CharacterCount,
    IReadOnlyList<GscFunctionInfo> Functions,
    IReadOnlyList<string> Events,
    IReadOnlyList<GscDiagnostic> Diagnostics
);

public sealed class GscAnalyzerService
{
    private static readonly Regex FunctionRegex = new(
        @"^\s*(?:function\s+)?([A-Za-z_][A-Za-z0-9_]*)\s*\([^;]*\)\s*\{",
        RegexOptions.Compiled
    );

    private static readonly Regex EventRegex = new(
        @"\b(level|self)\s+notify\s*\(\s*[""']([^""']+)[""']",
        RegexOptions.Compiled | RegexOptions.IgnoreCase
    );

    public string ReadFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("File path is required.");

        if (!File.Exists(path))
            throw new FileNotFoundException("GSC file not found.", path);

        if (!string.Equals(
            Path.GetExtension(path),
            ".gsc",
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Only .gsc source files can be opened in this viewer.");
        }

        return File.ReadAllText(path, Encoding.UTF8);
    }

    public GscAnalysisResult Analyze(string path, string content)
    {
        var functions = new List<GscFunctionInfo>();
        var events = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        var diagnostics = new List<GscDiagnostic>();

        string[] lines = content.Replace("\r\n", "\n").Split('\n');

        int braceBalance = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            string trimmed = line.Trim();

            if (trimmed.StartsWith("//"))
                continue;

            Match functionMatch = FunctionRegex.Match(line);

            if (functionMatch.Success)
            {
                functions.Add(new GscFunctionInfo(
                    functionMatch.Groups[1].Value,
                    i + 1
                ));
            }

            foreach (Match eventMatch in EventRegex.Matches(line))
            {
                events.Add(eventMatch.Groups[2].Value);
            }

            // Basic structural check only; this is not a full GSC parser.
            string withoutComment = line.Split(new[] { "//" }, 2,
                StringSplitOptions.None)[0];

            braceBalance += withoutComment.Count(c => c == '{');
            braceBalance -= withoutComment.Count(c => c == '}');

            if (braceBalance < 0)
            {
                diagnostics.Add(new GscDiagnostic(
                    "Warning",
                    "Closing brace detected without a matching opening brace.",
                    i + 1
                ));

                braceBalance = 0;
            }

            if (trimmed.Contains("TODO", StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Add(new GscDiagnostic(
                    "Info",
                    "TODO comment or marker detected.",
                    i + 1
                ));
            }
        }

        if (braceBalance > 0)
        {
            diagnostics.Add(new GscDiagnostic(
                "Warning",
                $"{braceBalance} potentially unmatched opening brace(s).",
                lines.Length
            ));
        }

        return new GscAnalysisResult(
            Path.GetFileName(path),
            lines.Length,
            content.Length,
            functions,
            events.OrderBy(x => x).ToList(),
            diagnostics
        );
    }
}
