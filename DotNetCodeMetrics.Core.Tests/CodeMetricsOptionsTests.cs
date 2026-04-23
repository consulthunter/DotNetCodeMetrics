using DotNetCodeMetrics.Core;

namespace DotNetCodeMetrics.Core.Tests;

public sealed class CodeMetricsOptionsTests
{
    [Fact]
    public void DefaultsUseOrdinalIgnoreCaseComparison()
    {
        var options = new CodeMetricsOptions();

        Assert.Equal(StringComparison.OrdinalIgnoreCase, options.StringComparison);
        Assert.Null(options.TargetKinds);
        Assert.False(options.Quiet);
    }

    [Fact]
    public void ForClassesFiltersToTypes()
    {
        var options = CodeMetricsOptions.ForClasses("Example.Widget");

        Assert.Equal("Example.Widget", options.FullyQualifiedName);
        Assert.Equal([CodeMetricTargetKind.Type], options.TargetKinds);
    }

    [Fact]
    public void ForTypesAllowsOmittedFullyQualifiedName()
    {
        var options = CodeMetricsOptions.ForTypes();

        Assert.Null(options.FullyQualifiedName);
        Assert.Equal([CodeMetricTargetKind.Type], options.TargetKinds);
    }

    [Fact]
    public void ForMethodsFiltersToMethods()
    {
        var options = CodeMetricsOptions.ForMethods("Example.Widget.Run");

        Assert.Equal("Example.Widget.Run", options.FullyQualifiedName);
        Assert.Equal([CodeMetricTargetKind.Method], options.TargetKinds);
    }

    [Fact]
    public void CustomTargetKindsArePreserved()
    {
        var options = new CodeMetricsOptions
        {
            TargetKinds = [CodeMetricTargetKind.Assembly, CodeMetricTargetKind.Namespace],
            Name = "Widget",
            FullyQualifiedName = "Example.Widget",
            FilePath = "Widget.cs",
            Quiet = true,
            StringComparison = StringComparison.Ordinal
        };

        Assert.Equal([CodeMetricTargetKind.Assembly, CodeMetricTargetKind.Namespace], options.TargetKinds);
        Assert.Equal("Widget", options.Name);
        Assert.Equal("Example.Widget", options.FullyQualifiedName);
        Assert.Equal("Widget.cs", options.FilePath);
        Assert.True(options.Quiet);
        Assert.Equal(StringComparison.Ordinal, options.StringComparison);
    }
}
