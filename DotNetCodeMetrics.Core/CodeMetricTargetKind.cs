namespace DotNetCodeMetrics.Core;

/// <summary>
/// Defines the kind of code element that a metric result describes.
/// </summary>
public enum CodeMetricTargetKind
{
    Assembly,
    Namespace,
    Type,
    Method,
    Property,
    Field,
    Event
}
