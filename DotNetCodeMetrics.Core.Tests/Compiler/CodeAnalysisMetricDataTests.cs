using DotNetCodeMetrics.Core.Compiler.CodeMetrics;
using Microsoft.CodeAnalysis;

namespace DotNetCodeMetrics.Core.Tests.Compiler;

public sealed class CodeAnalysisMetricDataTests
{
    [Fact]
    public void ComputeSynchronouslyThrowsForNullContext()
    {
        Assert.Throws<ArgumentNullException>("context", () => CodeAnalysisMetricData.ComputeSynchronously(null!));
    }

    [Fact]
    public void ComputeSynchronouslyThrowsForNullSymbol()
    {
        var context = TestCompilationFactory.CreateContext("public class Widget { }");

        Assert.Throws<ArgumentNullException>("symbol",
            () => CodeAnalysisMetricData.ComputeSynchronously((ISymbol)null!, context));
    }

    [Fact]
    public async Task ComputeAsyncReturnsCanceledTaskWhenContextIsCanceled()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();
        var compilation = TestCompilationFactory.CreateCompilation("public class Widget { }");
        var context = new CodeMetricsAnalysisContext(compilation, cancellationTokenSource.Token);

        var task = CodeAnalysisMetricData.ComputeAsync(compilation.Assembly, context);

        await Assert.ThrowsAsync<TaskCanceledException>(() => task);
    }

    [Fact]
    public void ComputeSynchronouslyForMethodCountsConditionalsAndCoupledTypes()
    {
        const string source = """
                              namespace Example
                              {
                                  public class Dependency { }
                                  public class Widget
                                  {
                                      public string Echo(Dependency dependency, int value)
                                      {
                                          if (value > 0 && dependency != null)
                                          {
                                              return dependency.ToString();
                                          }

                                          return string.Empty;
                                      }
                                  }
                              }
                              """;
        var compilation = TestCompilationFactory.CreateCompilation(source);
        var context = new CodeMetricsAnalysisContext(compilation, CancellationToken.None);
        var method = compilation.GetTypeByMetadataName("Example.Widget")!
            .GetMembers("Echo")
            .OfType<IMethodSymbol>()
            .Single();

        var metric = CodeAnalysisMetricData.ComputeSynchronously(method, context);

        Assert.Equal(SymbolKind.Method, metric.Symbol.Kind);
        Assert.Equal("Echo", metric.Symbol.Name);
        Assert.True(metric.SourceLines >= 8);
        Assert.True(metric.ExecutableLines >= 2);
        Assert.True(metric.CyclomaticComplexity > 1);
        Assert.InRange(metric.MaintainabilityIndex, 0, 100);
        Assert.Contains(metric.CoupledNamedTypes, type => type.ToDisplayString() == "Example.Dependency");
        Assert.DoesNotContain(metric.CoupledNamedTypes, type => type.SpecialType == SpecialType.System_Int32);
        Assert.Null(metric.DepthOfInheritance);
    }

    [Fact]
    public void ComputeSynchronouslyForTypeAggregatesChildrenAndInheritanceDepth()
    {
        const string source = """
                              namespace Example
                              {
                                  public class Base { }
                                  public class Dependency { }
                                  public class Derived : Base
                                  {
                                      private Dependency _dependency = new Dependency();
                                      public int Value { get; set; }
                                      public void Run(Dependency dependency)
                                      {
                                          if (dependency != null)
                                          {
                                              Value++;
                                          }
                                      }
                                  }
                              }
                              """;
        var compilation = TestCompilationFactory.CreateCompilation(source);
        var context = new CodeMetricsAnalysisContext(
            compilation,
            CancellationToken.None,
            symbol => symbol.SpecialType == SpecialType.System_Object);
        var type = compilation.GetTypeByMetadataName("Example.Derived")!;

        var metric = CodeAnalysisMetricData.ComputeSynchronously(type, context);

        Assert.Equal(SymbolKind.NamedType, metric.Symbol.Kind);
        Assert.Equal("Derived", metric.Symbol.Name);
        Assert.Equal(1, metric.DepthOfInheritance);
        Assert.True(metric.SourceLines >= 10);
        Assert.True(metric.CyclomaticComplexity >= 2);
        Assert.Contains(metric.Children, child => child.Symbol.Kind == SymbolKind.Field);
        Assert.Contains(metric.Children, child => child.Symbol.Kind == SymbolKind.Property);
        Assert.Contains(metric.Children, child => child.Symbol.Kind == SymbolKind.Method && child.Symbol.Name == "Run");
        Assert.DoesNotContain(metric.Children,
            child => child.Symbol.Kind == SymbolKind.Method &&
                     child.Symbol.Name.StartsWith("get_", StringComparison.Ordinal));
        Assert.Contains(metric.CoupledNamedTypes, coupledType => coupledType.ToDisplayString() == "Example.Dependency");
    }

    [Fact]
    public void ToStringIncludesMetricsAndChildLines()
    {
        const string source = """
                              namespace Example
                              {
                                  public class Widget
                                  {
                                      public void Run() { }
                                  }
                              }
                              """;
        var compilation = TestCompilationFactory.CreateCompilation(source);
        var context = new CodeMetricsAnalysisContext(compilation, CancellationToken.None);
        var type = compilation.GetTypeByMetadataName("Example.Widget")!;

        var metric = CodeAnalysisMetricData.ComputeSynchronously(type, context);
        var text = metric.ToString();

        Assert.Contains("Widget: (Lines:", text);
        Assert.Contains("MntIndex:", text);
        Assert.Contains("CycCxty:", text);
        Assert.Contains("Run(): (Lines:", text);
    }
}