namespace DotNetCodeMetrics.Core;

/// <summary>
/// Represents a source location for a metric target.
/// </summary>
public sealed record CodeMetricLocation(
    string FilePath,
    int StartLine,
    int StartColumn,
    int EndLine,
    int EndColumn);
