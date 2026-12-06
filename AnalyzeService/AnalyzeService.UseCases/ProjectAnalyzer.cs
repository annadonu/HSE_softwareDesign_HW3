using System.Text.RegularExpressions;

namespace AnalyzeService.UseCases;

public sealed class ProjectAnalyzer(IEnumerable<IProjectTemplate> templates) : IProjectAnalyzer
{
    public (string Language, IReadOnlyList<CheckResult> Checks) Analyze(IReadOnlyList<ProjectFile> files)
    {
        var paths = files.Select(file => file.Path).ToArray();
        var template = templates.FirstOrDefault(item => item.CanHandle(paths));

        if (template is null)
        {
            return ("unknown", new[]
            {
                new CheckResult(
                    "project-template",
                    false,
                    "No supported project template was detected. Supported templates: C# (.NET) and Python.")
            });
        }

        return (template.Language, template.Checks.Select(check => check.Run(files)).ToArray());
    }
}

public sealed class CSharpProjectTemplate : IProjectTemplate
{
    public string Language => "C#";

    public IReadOnlyList<ICheck> Checks { get; } = new ICheck[]
    {
        new CSharpProjectFileCheck(),
        new CSharpSourceCheck(),
        new CSharpEntryPointCheck()
    };

    public bool CanHandle(IReadOnlyList<string> files) => files.Any(path =>
        path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".sln", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));
}

public sealed class PythonProjectTemplate : IProjectTemplate
{
    public string Language => "Python";

    public IReadOnlyList<ICheck> Checks { get; } = new ICheck[]
    {
        new PythonSourceCheck(),
        new PythonEntryPointCheck()
    };

    public bool CanHandle(IReadOnlyList<string> files) => files.Any(path =>
        path.EndsWith(".py", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith("requirements.txt", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith("pyproject.toml", StringComparison.OrdinalIgnoreCase));
}

public sealed class CSharpProjectFileCheck : ICheck
{
    public string Name => "csharp-project-file";

    public CheckResult Run(IReadOnlyList<ProjectFile> files)
    {
        var passed = files.Any(file =>
            file.Path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
            || file.Path.EndsWith(".sln", StringComparison.OrdinalIgnoreCase)
            || file.Path.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase));

        return new(Name, passed, passed
            ? "A .NET project or solution file was found."
            : "No .csproj, .sln or .slnx file was found.");
    }
}

public sealed class CSharpSourceCheck : ICheck
{
    public string Name => "csharp-source";

    public CheckResult Run(IReadOnlyList<ProjectFile> files)
    {
        var passed = files.Any(file => file.Path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));
        return new(Name, passed, passed ? "C# source files were found." : "No .cs source files were found.");
    }
}

public sealed class CSharpEntryPointCheck : ICheck
{
    private static readonly Regex MainMethod = new(
        @"\bstatic\s+(?:async\s+)?(?:Task(?:<int>)?|void|int)\s+Main\s*\(",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex TopLevelStatement = new(
        @"(?m)^\s*(?:Console\s*\.|await\s+|using\s+var\s+)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public string Name => "csharp-entry-point";

    public CheckResult Run(IReadOnlyList<ProjectFile> files)
    {
        var source = string.Join("\n", files
            .Where(file => file.Path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .Select(file => file.Content));

        var passed = MainMethod.IsMatch(source) || TopLevelStatement.IsMatch(source);
        return new(Name, passed, passed
            ? "A possible entry point (Main method or top-level statement) was detected."
            : "No obvious Main method or top-level statements were detected. This is a heuristic check.");
    }
}

public sealed class PythonSourceCheck : ICheck
{
    public string Name => "python-source";

    public CheckResult Run(IReadOnlyList<ProjectFile> files)
    {
        var passed = files.Any(file => file.Path.EndsWith(".py", StringComparison.OrdinalIgnoreCase));
        return new(Name, passed, passed ? "Python source files were found." : "No .py source files were found.");
    }
}

public sealed class PythonEntryPointCheck : ICheck
{
    public string Name => "python-entry-point";

    public CheckResult Run(IReadOnlyList<ProjectFile> files)
    {
        var source = string.Join("\n", files
            .Where(file => file.Path.EndsWith(".py", StringComparison.OrdinalIgnoreCase))
            .Select(file => file.Content));

        var passed = source.Contains("if __name__", StringComparison.Ordinal)
            || Regex.IsMatch(source, @"(?m)^\s*def\s+main\s*\(", RegexOptions.CultureInvariant);

        return new(Name, passed, passed
            ? "A possible Python entry point was detected."
            : "No main function or __name__ guard was detected. This is a heuristic check.");
    }
}
