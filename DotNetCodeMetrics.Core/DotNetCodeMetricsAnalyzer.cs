using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis.MSBuild;
using System.Diagnostics;
using DotNetCodeMetrics.Core.Compiler.CodeMetrics;

namespace DotNetCodeMetrics.Core;

public static class DotNetCodeMetricsAnalyzer
{
    private static readonly object MSBuildRegistrationGate = new();

    /// <summary>
    /// Computes flattened code metric results for the given project or solution files.
    /// </summary>
    public static async Task<ImmutableArray<CodeMetricResult>> GetMetricsAsync(
        IEnumerable<string> projectsOrSolutions,
        CodeMetricsOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new CodeMetricsOptions();

        var metricData = await GetMetricDatasAsync(projectsOrSolutions, options.Quiet, cancellationToken).ConfigureAwait(false);
        var targetKinds = options.GetTargetKindSet();
        var builder = ImmutableArray.CreateBuilder<CodeMetricResult>();

        foreach (var (projectFilePath, data) in metricData)
        {
            AddMetricResults(projectFilePath, data, options, targetKinds, builder);
        }

        return builder.ToImmutable();
    }

    public static async Task<ImmutableArray<CodeMetricResult>> GetMetricsAsync(
        Solution solution,
        CodeMetricsOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new CodeMetricsOptions();

        var metricData = await GetMetricDatasAsync(solution, options.Quiet, cancellationToken).ConfigureAwait(false);
        var targetKinds = options.GetTargetKindSet();
        var builder = ImmutableArray.CreateBuilder<CodeMetricResult>();

        foreach (var (projectFilePath, data) in metricData)
        {
            AddMetricResults(projectFilePath, data, options, targetKinds, builder);
        }

        return builder.ToImmutable();
    }

    public static async Task<ImmutableArray<CodeMetricResult>> GetMetricsAsync(
        Project project,
        CodeMetricsOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new CodeMetricsOptions();

        var metricData = await GetMetricDataAsync(project, options.Quiet, cancellationToken).ConfigureAwait(false);
        var targetKinds = options.GetTargetKindSet();
        var builder = ImmutableArray.CreateBuilder<CodeMetricResult>();

        AddMetricResults(metricData.Item1, metricData.Item2, options, targetKinds, builder);

        return builder.ToImmutable();
    }

    public static async Task<ImmutableArray<(string, CodeAnalysisMetricData)>> GetMetricDatasAsync(
        IEnumerable<string> projectsOrSolutions,
        bool quiet,
        CancellationToken cancellationToken)
    {
        var builder = ImmutableArray.CreateBuilder<(string, CodeAnalysisMetricData)>();

        RegisterMSBuildDefaultsIfNeeded();

        using (var workspace = MSBuildWorkspace.Create())
        {
            foreach (var projectOrSolution in projectsOrSolutions)
            {
                if (IsSolutionFile(projectOrSolution))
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

    public static async Task<ImmutableArray<(string, CodeAnalysisMetricData)>> GetMetricDatasAsync(
        Solution solution,
        bool quiet,
        CancellationToken cancellationToken)
    {
        var builder = ImmutableArray.CreateBuilder<(string, CodeAnalysisMetricData)>();

        if (!quiet)
        {
            Console.WriteLine($"Computing code metrics for {Path.GetFileName(solution.FilePath)}...");
        }

        foreach (var project in solution.Projects)
        {
            var metricData = await GetMetricDataAsync(project, quiet, cancellationToken).ConfigureAwait(false);
            builder.Add(metricData);
        }

        return builder.ToImmutable();
    }

    public static async Task<(string, CodeAnalysisMetricData)> GetMetricDataAsync(
        Project project,
        bool quiet,
        CancellationToken cancellationToken)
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
        var compilation = await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
        var metricData = await CodeAnalysisMetricData.ComputeAsync(
            compilation!.Assembly,
            new CodeMetricsAnalysisContext(compilation, cancellationToken)).ConfigureAwait(false);

        return (project.FilePath!, metricData);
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

        var project = await workspace.OpenProjectAsync(projectFile, cancellationToken: cancellationToken).ConfigureAwait(false);

        if (!quiet)
        {
            Console.WriteLine($"Computing code metrics for {Path.GetFileName(projectFile)}...");
        }

        if (!project.SupportsCompilation)
        {
            throw new NotSupportedException("Project must support compilation.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var compilation = await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
        var metricData = await CodeAnalysisMetricData.ComputeAsync(compilation!.Assembly, new CodeMetricsAnalysisContext(compilation, cancellationToken)).ConfigureAwait(false);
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

        var solution = await workspace.OpenSolutionAsync(solutionFile, cancellationToken: cancellationToken).ConfigureAwait(false);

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

            var metricData = await GetMetricDataAsync(project, quiet, cancellationToken).ConfigureAwait(false);
            builder.Add(metricData);
        }
    }

    private static void RegisterMSBuildDefaultsIfNeeded()
    {
        if (MSBuildLocator.IsRegistered)
        {
            return;
        }

        lock (MSBuildRegistrationGate)
        {
            if (!MSBuildLocator.IsRegistered)
            {
                MSBuildLocator.RegisterDefaults();
            }
        }
    }

    private static bool IsSolutionFile(string path)
        => path.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) ||
           path.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase);

    private static void AddMetricResults(
        string projectFilePath,
        CodeAnalysisMetricData data,
        CodeMetricsOptions options,
        ImmutableHashSet<CodeMetricTargetKind>? targetKinds,
        ImmutableArray<CodeMetricResult>.Builder builder)
    {
        var result = CreateMetricResult(projectFilePath, data);
        if (Matches(result, options, targetKinds))
        {
            builder.Add(result);
        }

        foreach (var child in data.Children)
        {
            AddMetricResults(projectFilePath, child, options, targetKinds, builder);
        }
    }

    private static CodeMetricResult CreateMetricResult(string projectFilePath, CodeAnalysisMetricData data)
    {
        var symbol = data.Symbol;
        var coupledTypes = data.CoupledNamedTypes
            .Select(type => type.ToDisplayString())
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToImmutableArray();

        return new CodeMetricResult(
            projectFilePath,
            GetTargetKind(symbol),
            symbol.GetDocumentationCommentId(),
            GetName(symbol),
            symbol.ToDisplayString(),
            GetLocation(symbol),
            data.MaintainabilityIndex,
            data.CyclomaticComplexity,
            data.CoupledNamedTypes.Count,
            coupledTypes,
            data.SourceLines,
            data.ExecutableLines,
            data.DepthOfInheritance);
    }

    private static bool Matches(
        CodeMetricResult result,
        CodeMetricsOptions options,
        ImmutableHashSet<CodeMetricTargetKind>? targetKinds)
    {
        if (targetKinds is { Count: > 0 } && !targetKinds.Contains(result.Kind))
        {
            return false;
        }

        if (options.Name != null && !string.Equals(result.Name, options.Name, options.StringComparison))
        {
            return false;
        }

        if (options.FullyQualifiedName != null &&
            !string.Equals(result.FullyQualifiedName, options.FullyQualifiedName, options.StringComparison))
        {
            return false;
        }

        if (options.FilePath != null &&
            !string.Equals(result.Location?.FilePath, options.FilePath, options.StringComparison))
        {
            return false;
        }

        return true;
    }

    private static CodeMetricTargetKind GetTargetKind(ISymbol symbol)
        => symbol.Kind switch
        {
            SymbolKind.Assembly => CodeMetricTargetKind.Assembly,
            SymbolKind.Namespace => CodeMetricTargetKind.Namespace,
            SymbolKind.NamedType => CodeMetricTargetKind.Type,
            SymbolKind.Method => CodeMetricTargetKind.Method,
            SymbolKind.Property => CodeMetricTargetKind.Property,
            SymbolKind.Field => CodeMetricTargetKind.Field,
            SymbolKind.Event => CodeMetricTargetKind.Event,
            _ => throw new NotSupportedException()
        };

    private static string GetName(ISymbol symbol)
        => symbol.Kind switch
        {
            SymbolKind.NamedType => symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            SymbolKind.Method or SymbolKind.Property or SymbolKind.Field or SymbolKind.Event
                => symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            _ => symbol.Name
        };

    private static CodeMetricLocation? GetLocation(ISymbol symbol)
    {
        var location = symbol.Locations.FirstOrDefault(static location => location.IsInSource);
        if (location == null)
        {
            return null;
        }

        var span = location.GetLineSpan();
        return new CodeMetricLocation(
            location.SourceTree?.FilePath ?? span.Path,
            span.StartLinePosition.Line + 1,
            span.StartLinePosition.Character + 1,
            span.EndLinePosition.Line + 1,
            span.EndLinePosition.Character + 1);
    }
}
