using System.Collections.Immutable;
using DotNetCodeMetrics.Core;

namespace DotNetCodeMetrics.Core.Tests;

public sealed class CodeMetricModelTests
{
    [Fact]
    public void CodeMetricLocationExposesConstructorValues()
    {
        var location = new CodeMetricLocation("Widget.cs", 3, 5, 7, 11);

        Assert.Equal("Widget.cs", location.FilePath);
        Assert.Equal(3, location.StartLine);
        Assert.Equal(5, location.StartColumn);
        Assert.Equal(7, location.EndLine);
        Assert.Equal(11, location.EndColumn);
    }

    [Fact]
    public void CodeMetricResultExposesConstructorValues()
    {
        var location = new CodeMetricLocation("Widget.cs", 1, 2, 3, 4);
        var coupledNamedTypes = ImmutableArray.Create("System.String", "Example.Dependency");

        var result = new CodeMetricResult(
            "Widget.csproj",
            CodeMetricTargetKind.Type,
            "T:Example.Widget",
            "Widget",
            "Example.Widget",
            location,
            MaintainabilityIndex: 91,
            CyclomaticComplexity: 4,
            ClassCoupling: 2,
            coupledNamedTypes,
            SourceLines: 25,
            ExecutableLines: 12,
            DepthOfInheritance: 1);

        Assert.Equal("Widget.csproj", result.ProjectFilePath);
        Assert.Equal(CodeMetricTargetKind.Type, result.Kind);
        Assert.Equal("T:Example.Widget", result.SymbolId);
        Assert.Equal("Widget", result.Name);
        Assert.Equal("Example.Widget", result.FullyQualifiedName);
        Assert.Equal(location, result.Location);
        Assert.Equal(91, result.MaintainabilityIndex);
        Assert.Equal(4, result.CyclomaticComplexity);
        Assert.Equal(2, result.ClassCoupling);
        Assert.Equal(coupledNamedTypes, result.CoupledNamedTypes);
        Assert.Equal(25, result.SourceLines);
        Assert.Equal(12, result.ExecutableLines);
        Assert.Equal(1, result.DepthOfInheritance);
    }

    [Fact]
    public void CodeMetricResultUsesRecordValueEquality()
    {
        var first = new CodeMetricResult(
            "Widget.csproj",
            CodeMetricTargetKind.Method,
            "M:Example.Widget.Run",
            "Run",
            "Example.Widget.Run",
            null,
            100,
            1,
            0,
            [],
            5,
            3,
            null);

        var second = first with { };

        Assert.Equal(first, second);
        Assert.NotSame(first, second);
    }
}
