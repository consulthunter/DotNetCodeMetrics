using System.Collections.Immutable;

namespace DotNetCodeMetrics.Core;

/// <summary>
/// Represents code metrics for a single assembly, namespace, type, or member.
/// </summary>
public sealed record CodeMetricResult(
    string ProjectFilePath,
    CodeMetricTargetKind Kind,
    string? SymbolId,
    string Name,
    string FullyQualifiedName,
    CodeMetricLocation? Location,
    int MaintainabilityIndex,
    int CyclomaticComplexity,
    int ClassCoupling,
    ImmutableArray<string> CoupledNamedTypes,
    long SourceLines,
    long ExecutableLines,
    int? DepthOfInheritance);
