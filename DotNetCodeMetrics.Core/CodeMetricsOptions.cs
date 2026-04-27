using System.Collections.Immutable;

namespace DotNetCodeMetrics.Core;

/// <summary>
/// Options used to filter and compute public code metric results.
/// </summary>
public sealed class CodeMetricsOptions
{
    /// <summary>
    /// Silence console progress output while projects and solutions are loaded.
    /// </summary>
    public bool Quiet { get; init; }

    /// <summary>
    /// Optional set of target kinds to return. When omitted, all target kinds are returned.
    /// </summary>
    public IEnumerable<CodeMetricTargetKind>? TargetKinds { get; init; }

    /// <summary>
    /// Optional exact display name filter.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Optional exact fully-qualified display name filter.
    /// </summary>
    public string? FullyQualifiedName { get; init; }

    /// <summary>
    /// Optional exact source file path filter.
    /// </summary>
    public string? FilePath { get; init; }

    /// <summary>
    /// Comparison used for string filters. Defaults to ordinal ignore-case for predictable path and name matching.
    /// </summary>
    public StringComparison StringComparison { get; init; } = StringComparison.OrdinalIgnoreCase;

    internal ImmutableHashSet<CodeMetricTargetKind>? GetTargetKindSet()
    {
        return TargetKinds?.ToImmutableHashSet();
    }

    public static CodeMetricsOptions ForTypes(string? fullyQualifiedName = null)
    {
        return new CodeMetricsOptions
        {
            TargetKinds = [CodeMetricTargetKind.Type],
            FullyQualifiedName = fullyQualifiedName
        };
    }

    public static CodeMetricsOptions ForClasses(string? fullyQualifiedName = null)
    {
        return ForTypes(fullyQualifiedName);
    }

    public static CodeMetricsOptions ForMethods(string? fullyQualifiedName = null)
    {
        return new CodeMetricsOptions
        {
            TargetKinds = [CodeMetricTargetKind.Method],
            FullyQualifiedName = fullyQualifiedName
        };
    }
}