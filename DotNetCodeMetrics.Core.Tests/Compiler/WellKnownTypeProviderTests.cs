using DotNetCodeMetrics.Core.Compiler;

namespace DotNetCodeMetrics.Core.Tests.Compiler;

public sealed class WellKnownTypeProviderTests
{
    [Fact]
    public void GetOrCreateReturnsSameProviderForSameCompilation()
    {
        var compilation = TestCompilationFactory.CreateCompilation("public class Widget { }");

        var first = WellKnownTypeProvider.GetOrCreate(compilation);
        var second = WellKnownTypeProvider.GetOrCreate(compilation);

        Assert.Same(first, second);
    }

    [Fact]
    public void GetOrCreateTypeByMetadataNameReturnsCompilationType()
    {
        var compilation = TestCompilationFactory.CreateCompilation("namespace Example { public class Widget { } }");
        var provider = WellKnownTypeProvider.GetOrCreate(compilation);

        var type = provider.GetOrCreateTypeByMetadataName("Example.Widget");

        Assert.NotNull(type);
        Assert.Equal("Example.Widget", type.ToDisplayString());
    }

    [Fact]
    public void GetOrCreateTypeByMetadataNameReturnsNullForMissingType()
    {
        var compilation = TestCompilationFactory.CreateCompilation("public class Widget { }");
        var provider = WellKnownTypeProvider.GetOrCreate(compilation);

        var type = provider.GetOrCreateTypeByMetadataName("Example.Missing");

        Assert.Null(type);
    }
}
