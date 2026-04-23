using System.Text;

namespace DotNetCodeMetrics.Tool.Tests;

public sealed class ProgramTests
{
    private static readonly object ConsoleLock = new();

    [Fact]
    public void MainReturnsUsageForHelp()
    {
        var result = Run("--help");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Usage: code-metrics [options]", result.Output);
    }

    [Fact]
    public void MainReturnsUsageForUnknownArgument()
    {
        var result = Run("--wat");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Unknown argument '--wat'.", result.Output);
    }

    [Fact]
    public void MainReturnsUsageWhenProjectHasNoValue()
    {
        var result = Run("-p");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Option '-p' requires at least one value.", result.Output);
    }

    [Theory]
    [InlineData("--project=")]
    [InlineData("--solution=")]
    public void MainReturnsUsageWhenEqualsOptionHasNoValue(string option)
    {
        var result = Run(option);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("requires at least one value.", result.Output);
    }

    [Theory]
    [InlineData("-o")]
    [InlineData("--out")]
    [InlineData("--out=")]
    public void MainReturnsUsageWhenOutputHasNoValue(string option)
    {
        var result = Run(option);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("requires a non-empty value.", result.Output);
    }

    [Fact]
    public void MainReturnsRequiresProjectOrSolutionWhenNoTargetProvided()
    {
        var result = Run("-q");

        Assert.Equal(3, result.ExitCode);
        Assert.Contains("No project or solution provided.", result.Output);
    }

    [Fact]
    public void MainReturnsFileNotExistsForMissingProject()
    {
        var result = Run("--project", "missing.csproj");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("File 'missing.csproj' does not exist.", result.Output);
    }

    [Fact]
    public void MainReturnsFileNotExistsForMissingProjectUsingEqualsSyntax()
    {
        var result = Run("--project=missing.csproj");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("File 'missing.csproj' does not exist.", result.Output);
    }

    [Fact]
    public void MainReturnsFileNotExistsForMissingSolutionUsingEqualsSyntax()
    {
        var result = Run("--solution=missing.sln");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("File 'missing.sln' does not exist.", result.Output);
    }

    [Fact]
    public void MainReturnsNotSupportedProjectForExistingNonProjectFile()
    {
        var filePath = CreateTemporaryFile(".txt");

        try
        {
            var result = Run("--project", filePath);

            Assert.Equal(5, result.ExitCode);
            Assert.Contains($"File '{filePath}' is not a C# or VB project file.", result.Output);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void MainReturnsNotASolutionForExistingNonSolutionFile()
    {
        var filePath = CreateTemporaryFile(".txt");

        try
        {
            var result = Run("--solution", filePath);

            Assert.Equal(4, result.ExitCode);
            Assert.Contains($"File '{filePath}' is not a solution file.", result.Output);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    private static string CreateTemporaryFile(string extension)
    {
        var filePath = Path.ChangeExtension(Path.GetTempFileName(), extension);
        File.WriteAllText(filePath, "");
        return filePath;
    }

    private static (int ExitCode, string Output) Run(params string[] args)
    {
        lock (ConsoleLock)
        {
            var originalOut = Console.Out;
            using var output = new StringWriter(new StringBuilder());
            Console.SetOut(output);

            try
            {
                return (Program.Main(args), output.ToString());
            }
            finally
            {
                Console.SetOut(originalOut);
            }
        }
    }
}
