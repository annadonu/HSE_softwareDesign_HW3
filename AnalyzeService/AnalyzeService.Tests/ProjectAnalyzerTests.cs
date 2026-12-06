using AnalyzeService.UseCases;
using Xunit;

namespace AnalyzeService.Tests;

public sealed class ProjectAnalyzerTests
{
    private readonly IProjectAnalyzer _analyzer = new ProjectAnalyzer(
        new IProjectTemplate[] { new CSharpProjectTemplate(), new PythonProjectTemplate() });

    [Fact]
    public void EmptyFiles_AreUnsupported()
    {
        var result = _analyzer.Analyze(Array.Empty<ProjectFile>());
        Assert.Equal("unknown", result.Language);
        Assert.Contains(result.Checks, check => !check.Passed);
    }

    [Fact]
    public void ReadmeOnly_IsUnsupported()
    {
        var result = _analyzer.Analyze(new[] { new ProjectFile("README.md", "hello") });
        Assert.Equal("unknown", result.Language);
    }

    [Fact]
    public void ValidCSharpProject_PassesChecks()
    {
        var files = new[]
        {
            new ProjectFile("App.csproj", "<Project />"),
            new ProjectFile("Program.cs", "Console.WriteLine(\"Hello\");")
        };

        var result = _analyzer.Analyze(files);

        Assert.Equal("C#", result.Language);
        Assert.All(result.Checks, check => Assert.True(check.Passed));
    }

    [Fact]
    public void CSharpWithoutSource_FailsSourceCheck()
    {
        var result = _analyzer.Analyze(new[] { new ProjectFile("App.csproj", "<Project />") });
        Assert.Contains(result.Checks, check => check.Name == "csharp-source" && !check.Passed);
    }

    [Fact]
    public void CSharpWithoutEntryPoint_FailsEntryPointCheck()
    {
        var files = new[]
        {
            new ProjectFile("App.csproj", "<Project />"),
            new ProjectFile("Helper.cs", "public sealed class Helper { public void Run() { } }")
        };

        var result = _analyzer.Analyze(files);

        Assert.Contains(result.Checks, check => check.Name == "csharp-entry-point" && !check.Passed);
    }

    [Fact]
    public void CSharpWithMainMethod_PassesEntryPointCheck()
    {
        var files = new[]
        {
            new ProjectFile("App.csproj", "<Project />"),
            new ProjectFile("Program.cs", "public class Program { public static void Main(string[] args) { } }")
        };

        var result = _analyzer.Analyze(files);

        Assert.Contains(result.Checks, check => check.Name == "csharp-entry-point" && check.Passed);
    }

    [Fact]
    public void PythonWithMainGuard_PassesChecks()
    {
        var source = "def main():\n    pass\n\nif __name__ == '__main__':\n    main()";
        var result = _analyzer.Analyze(new[] { new ProjectFile("main.py", source) });

        Assert.Equal("Python", result.Language);
        Assert.All(result.Checks, check => Assert.True(check.Passed));
    }

    [Fact]
    public void PythonWithoutEntryPoint_FailsEntryPointCheck()
    {
        var result = _analyzer.Analyze(new[] { new ProjectFile("main.py", "print('hello')") });
        Assert.Contains(result.Checks, check => check.Name == "python-entry-point" && !check.Passed);
    }

    [Fact]
    public void PythonRequirementsWithoutSource_FailsSourceCheck()
    {
        var result = _analyzer.Analyze(new[] { new ProjectFile("requirements.txt", "requests==2.32.0") });
        Assert.Equal("Python", result.Language);
        Assert.Contains(result.Checks, check => check.Name == "python-source" && !check.Passed);
    }

    [Fact]
    public void PythonMainFunction_IsRecognized()
    {
        var result = _analyzer.Analyze(new[] { new ProjectFile("app.py", "def main():\n    print('ok')") });
        Assert.Contains(result.Checks, check => check.Name == "python-entry-point" && check.Passed);
    }
}
