using DotNetCodeMetrics.Core.Compiler.CodeMetrics;

namespace DotNetCodeMetrics.Core.Tests.Compiler;

public sealed class CodeMetricsAnalysisContextTests
{
    [Fact]
    public void ConstructorInitializesCompilationProviderAndCancellationToken()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        var compilation = TestCompilationFactory.CreateCompilation("public class Widget { }");

        var context = new CodeMetricsAnalysisContext(compilation, cancellationTokenSource.Token);

        Assert.Same(compilation, context.Compilation);
        Assert.Same(context.WellKnownTypeProvider,
            DotNetCodeMetrics.Core.Compiler.WellKnownTypeProvider.GetOrCreate(compilation));
        Assert.Equal(cancellationTokenSource.Token, context.CancellationToken);
        Assert.False(context.IsExcludedFromInheritanceCountFunc(compilation.ObjectType));
    }

    [Fact]
    public void ConstructorUsesCustomInheritanceExclusion()
    {
        var compilation = TestCompilationFactory.CreateCompilation("public class Widget { }");
        var context = new CodeMetricsAnalysisContext(
            compilation,
            CancellationToken.None,
            symbol => symbol.SpecialType == Microsoft.CodeAnalysis.SpecialType.System_Object);

        Assert.True(context.IsExcludedFromInheritanceCountFunc(compilation.ObjectType));
    }
}