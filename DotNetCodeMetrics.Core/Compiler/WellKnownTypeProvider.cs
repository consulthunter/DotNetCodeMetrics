using Microsoft.CodeAnalysis;
using System;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace DotNetCodeMetrics.Core.Compiler;

public class WellKnownTypeProvider
{
    // Static cache: one provider per compilation. Keys are held weakly, so the cache never keeps a
    // compilation alive in a long-running host.
    private static readonly ConditionalWeakTable<Compilation, WellKnownTypeProvider> s_providerCache
        = new();

    // Instance cache: type name → INamedTypeSymbol
    private readonly ConcurrentDictionary<string, INamedTypeSymbol?> _typeCache
        = new(StringComparer.Ordinal);

    private readonly Compilation _compilation;

    private WellKnownTypeProvider(Compilation compilation)
    {
        _compilation = compilation;
    }

    // Mimics the original Roslyn GetOrCreate(compilation)
    public static WellKnownTypeProvider GetOrCreate(Compilation compilation)
    {
        return s_providerCache.GetValue(compilation, c => new WellKnownTypeProvider(c));
    }

    // Looks up type in compilation, caches result
    public INamedTypeSymbol? GetOrCreateTypeByMetadataName(string fullTypeName)
    {
        return _typeCache.GetOrAdd(fullTypeName, name => _compilation.GetTypeByMetadataName(name));
    }
}