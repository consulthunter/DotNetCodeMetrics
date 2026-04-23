using System.Collections.Immutable;
using DotNetCodeMetrics.Core.Compiler;
using DotNetCodeMetrics.Core.Compiler.CodeMetrics;
using Microsoft.CodeAnalysis;

namespace DotNetCodeMetrics.Core.Tests.Compiler;

public sealed class MetricsHelperTests
{
    [Theory]
    [InlineData(171.0, 100)]
    [InlineData(85.5, 50)]
    [InlineData(-10.0, 0)]
    public void NormalizeAndRoundMaintainabilityIndexNormalizesToZeroToOneHundred(double value, int expected)
    {
        Assert.Equal(expected, MetricsHelper.NormalizeAndRoundMaintainabilityIndex(value));
    }

    [Theory]
    [InlineData(7, 2, 4)]
    [InlineData(5, 2, 2)]
    public void GetAverageRoundedMetricValueUsesMathRoundSemantics(int total, int childrenCount, int expected)
    {
        Assert.Equal(expected, MetricsHelper.GetAverageRoundedMetricValue(total, childrenCount));
    }

    [Fact]
    public void AddCoupledNamedTypesIgnoresPrimitiveTypesAndAddsCustomTypes()
    {
        const string source = """
                              namespace Example
                              {
                                  public class Dependency { }
                                  public class Widget
                                  {
                                      public Dependency Get(int value) => new Dependency();
                                  }
                              }
                              """;
        var compilation = TestCompilationFactory.CreateCompilation(source);
        var provider = WellKnownTypeProvider.GetOrCreate(compilation);
        var builder = ImmutableHashSet.CreateBuilder<INamedTypeSymbol>(SymbolEqualityComparer.Default);

        MetricsHelper.AddCoupledNamedTypes(builder, provider, compilation.GetSpecialType(SpecialType.System_Int32));
        MetricsHelper.AddCoupledNamedTypes(builder, provider, compilation.GetTypeByMetadataName("Example.Dependency")!);

        var coupledTypes = builder.Select(type => type.ToDisplayString()).ToArray();
        Assert.Equal(["Example.Dependency"], coupledTypes);
    }

    [Fact]
    public void RemoveContainingTypesRemovesSymbolContainingTypeChain()
    {
        const string source = """
                              namespace Example
                              {
                                  public class Outer
                                  {
                                      public class Inner
                                      {
                                          public void Run() { }
                                      }
                                  }
                              }
                              """;
        var compilation = TestCompilationFactory.CreateCompilation(source);
        var outer = compilation.GetTypeByMetadataName("Example.Outer")!;
        var inner = compilation.GetTypeByMetadataName("Example.Outer+Inner")!;
        var method = inner.GetMembers("Run").OfType<IMethodSymbol>().Single();
        var builder = ImmutableHashSet.CreateBuilder<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        builder.Add(outer);
        builder.Add(inner);

        MetricsHelper.RemoveContainingTypes(method, builder);

        Assert.Empty(builder);
    }
}