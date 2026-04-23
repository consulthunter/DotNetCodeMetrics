using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using DotNetCodeMetrics.Core.Compiler.CodeMetrics;

namespace DotNetCodeMetrics.Core.Tests.Compiler;

internal static class TestCompilationFactory
{
    internal static CSharpCompilation CreateCompilation(string source)
    {
        var references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))!
            .Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path) is
                "System.Private.CoreLib.dll" or
                "System.Runtime.dll" or
                "System.Console.dll" or
                "System.Linq.dll" or
                "System.Collections.dll" or
                "netstandard.dll")
            .Select(path => MetadataReference.CreateFromFile(path));

        return CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: [CSharpSyntaxTree.ParseText(source)],
            references: references,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    internal static CodeMetricsAnalysisContext CreateContext(string source)
        => new(CreateCompilation(source), CancellationToken.None);
}
