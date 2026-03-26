using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;
using System.Diagnostics;
using DotNetCodeMetrics.Core.Compiler.CodeMetrics;

namespace DotNetCodeMetrics.Core;

public static class DotNetCodeMetricsAnalyzer
{
    public static async Task<ImmutableArray<(string, CodeAnalysisMetricData)>> GetMetricDatasAsync(
        IEnumerable<string> projectsOrSolutions,
        bool quiet,
        CancellationToken cancellationToken)
    {
        var builder = ImmutableArray.CreateBuilder<(string, CodeAnalysisMetricData)>();

        using (var workspace = MSBuildWorkspace.Create())
        {
            foreach (var projectOrSolution in projectsOrSolutions)
            {
                if (projectOrSolution.EndsWith(".sln", StringComparison.OrdinalIgnoreCase))
                {
                    await ComputeSolutionMetricDataAsync(workspace, projectOrSolution, builder, quiet, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    Debug.Assert(projectOrSolution.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ||
                                 projectOrSolution.EndsWith(".vbproj", StringComparison.OrdinalIgnoreCase));
                    await ComputeProjectMetricDataAsync(workspace, projectOrSolution, builder, quiet, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        return builder.ToImmutable();
    }

    private static async Task ComputeProjectMetricDataAsync(
        MSBuildWorkspace workspace,
        string projectFile,
        ImmutableArray<(string, CodeAnalysisMetricData)>.Builder builder,
        bool quiet,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!quiet)
        {
            Console.WriteLine($"Loading {Path.GetFileName(projectFile)}...");
        }

        var project = await workspace.OpenProjectAsync(projectFile, cancellationToken: CancellationToken.None).ConfigureAwait(false);

        if (!quiet)
        {
            Console.WriteLine($"Computing code metrics for {Path.GetFileName(projectFile)}...");
        }

        if (!project.SupportsCompilation)
        {
            throw new NotSupportedException("Project must support compilation.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var compilation = await project.GetCompilationAsync(CancellationToken.None).ConfigureAwait(false);
        var metricData = await CodeAnalysisMetricData.ComputeAsync(compilation!.Assembly, new CodeMetricsAnalysisContext(compilation, CancellationToken.None)).ConfigureAwait(false);
        builder.Add((projectFile, metricData));
    }

    private static async Task ComputeSolutionMetricDataAsync(
        MSBuildWorkspace workspace,
        string solutionFile,
        ImmutableArray<(string, CodeAnalysisMetricData)>.Builder builder,
        bool quiet,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!quiet)
        {
            Console.WriteLine($"Loading {Path.GetFileName(solutionFile)}...");
        }

        var solution = await workspace.OpenSolutionAsync(solutionFile, cancellationToken: CancellationToken.None).ConfigureAwait(false);

        if (!quiet)
        {
            Console.WriteLine($"Computing code metrics for {Path.GetFileName(solutionFile)}...");
        }

        foreach (var project in solution.Projects)
        {
            if (!quiet)
            {
                Console.WriteLine($"    Computing code metrics for {Path.GetFileName(project.FilePath)}...");
            }

            if (!project.SupportsCompilation)
            {
                throw new NotSupportedException("Project must support compilation.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            var compilation = await project.GetCompilationAsync(CancellationToken.None).ConfigureAwait(false);
            var metricData = await CodeAnalysisMetricData.ComputeAsync(compilation!.Assembly, new CodeMetricsAnalysisContext(compilation, CancellationToken.None)).ConfigureAwait(false);
            builder.Add((project.FilePath!, metricData));
        }
    }
}