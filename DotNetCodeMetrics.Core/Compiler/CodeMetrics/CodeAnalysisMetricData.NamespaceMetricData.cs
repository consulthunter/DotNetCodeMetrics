// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;

namespace DotNetCodeMetrics.Core.Compiler.CodeMetrics;

public abstract partial class CodeAnalysisMetricData
{
    private sealed class NamespaceMetricData : CodeAnalysisMetricData
    {
        internal NamespaceMetricData(
            INamespaceSymbol symbol,
            int maintainabilityIndex,
            ImmutableHashSet<INamedTypeSymbol> coupledNamedTypes,
            long linesOfCode,
            int cyclomaticComplexity,
            int? depthOfInheritance,
            ImmutableArray<CodeAnalysisMetricData> children)
            : base(symbol, maintainabilityIndex, ComputationalComplexityMetrics.Default,
                coupledNamedTypes, linesOfCode, cyclomaticComplexity, depthOfInheritance, children)
        {
        }

        internal static async Task<NamespaceMetricData> ComputeAsync(INamespaceSymbol @namespace,
            CodeMetricsAnalysisContext context)
        {
            var children = await ComputeAsync(GetChildSymbols(@namespace), context).ConfigureAwait(false);
            return ComputeFromChildren(@namespace, children, context);
        }

        internal static NamespaceMetricData ComputeSynchronously(INamespaceSymbol @namespace,
            CodeMetricsAnalysisContext context)
        {
            var children = ComputeSynchronously(GetChildSymbols(@namespace), context);
            return ComputeFromChildren(@namespace, children, context);
        }

        private static NamespaceMetricData ComputeFromChildren(INamespaceSymbol @namespace,
            ImmutableArray<CodeAnalysisMetricData> children, CodeMetricsAnalysisContext context)
        {
            var coupledTypesBuilder = ImmutableHashSet.CreateBuilder<INamedTypeSymbol>();
            var maintainabilityIndexTotal = 0;
            var cyclomaticComplexity = 0;
            var depthOfInheritance = 0;
            long childrenLinesOfCode = 0;

            foreach (var child in children)
            {
                MetricsHelper.AddCoupledNamedTypes(coupledTypesBuilder, context.WellKnownTypeProvider,
                    child.CoupledNamedTypes);
                maintainabilityIndexTotal += child.MaintainabilityIndex;
                cyclomaticComplexity += child.CyclomaticComplexity;
                depthOfInheritance = Math.Max(child.DepthOfInheritance.GetValueOrDefault(), depthOfInheritance);

                // Avoid double counting lines for nested types.
                if (child.Symbol.ContainingType == null) childrenLinesOfCode += child.SourceLines;
            }

            var linesOfCode = @namespace.IsImplicitlyDeclared
                ? childrenLinesOfCode
                : MetricsHelper.GetLinesOfCode(@namespace.DeclaringSyntaxReferences, @namespace, context);
            var maintainabilityIndex = !children.IsEmpty
                ? MetricsHelper.GetAverageRoundedMetricValue(maintainabilityIndexTotal, children.Length)
                : 100;
            return new NamespaceMetricData(@namespace, maintainabilityIndex,
                coupledTypesBuilder.ToImmutable(), linesOfCode, cyclomaticComplexity, depthOfInheritance, children);
        }

        private static ImmutableArray<INamespaceOrTypeSymbol> GetChildSymbols(INamespaceSymbol @namespace)
        {
            // Compat: Create child nodes for types and nested types within the namespace.
            //         Child namespaces are directly child nodes of assembly.
            var typesInNamespace = new HashSet<INamedTypeSymbol>();
            foreach (var typeMember in @namespace.GetTypeMembers()) processType(typeMember);

            var builder = ImmutableArray.CreateBuilder<INamespaceOrTypeSymbol>();
            foreach (var namedType in typesInNamespace.OrderBy(t => t.ToDisplayString())) builder.Add(namedType);

            return builder.ToImmutable();

            void processType(INamedTypeSymbol namedType)
            {
                typesInNamespace.Add(namedType);
                foreach (var nestedType in namedType.GetTypeMembers()) processType(nestedType);
            }
        }
    }
}