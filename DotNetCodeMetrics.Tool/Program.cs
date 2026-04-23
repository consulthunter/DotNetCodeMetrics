// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.Build.Locator;
using DotNetCodeMetrics.Core;
using DotNetCodeMetrics.Core.Compiler.CodeMetrics;

#nullable enable
namespace DotNetCodeMetrics.Tool
{
    internal sealed class Program
    {
        private sealed class Options
        {
            public List<string> Projects { get; } = [];

            public List<string> Solutions { get; } = [];

            public string? OutputFile { get; set; }

            public bool Quiet { get; set; }
        }

        public static int Main(string[] args)
        {
            using var tokenSource = new CancellationTokenSource();
            Console.CancelKeyPress += delegate
            {
                tokenSource.Cancel();
            };

            if (!TryParseOptions(args, out var options))
            {
                return (int)ErrorCode.Usage;
            }

            return RunAsync(options, tokenSource.Token).GetAwaiter().GetResult();
        }

        private static async Task<int> RunAsync(Options options, CancellationToken cancellationToken)
        {
            var projectsOrSolutions = new List<string>();

            foreach (var project in options.Projects)
            {
                if (!File.Exists(project))
                {
                    return (int)fileNotExists(project);
                }

                if (!project.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) &&
                    !project.EndsWith(".vbproj", StringComparison.OrdinalIgnoreCase))
                {
                    return (int)notASupportedProject(project);
                }

                projectsOrSolutions.Add(project);
            }

            foreach (var solution in options.Solutions)
            {
                if (!File.Exists(solution))
                {
                    return (int)fileNotExists(solution);
                }

                if (!IsSolutionFile(solution))
                {
                    return (int)notASolution(solution);
                }

                projectsOrSolutions.Add(solution);
            }

            if (projectsOrSolutions.Count == 0)
            {
                return (int)requiresProjectOrSolution();
            }

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                MSBuildLocator.RegisterDefaults();

                cancellationToken.ThrowIfCancellationRequested();
                ImmutableArray<(string, CodeAnalysisMetricData)> metricDatas;
                try
                {
                    metricDatas = await DotNetCodeMetricsAnalyzer.GetMetricDatasAsync(projectsOrSolutions, options.Quiet, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Console.Write(ex.Message);
                    return (int)ErrorCode.ComputeException;
                }

                cancellationToken.ThrowIfCancellationRequested();
                var errorCode = await WriteOutputAsync(metricDatas, options.OutputFile, options.Quiet).ConfigureAwait(false);
                if (!options.Quiet && errorCode == ErrorCode.None)
                {
                    Console.WriteLine("Completed Successfully.");
                }

                return (int)errorCode;
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("Operation Cancelled.");
                return -1;
            }
        }

        private static async Task<ErrorCode> WriteOutputAsync(ImmutableArray<(string, CodeAnalysisMetricData)> metricDatas, string? outputFile, bool quiet)
        {
            XmlTextWriter? metricFile = null;
            try
            {
                // Create the writer
                if (outputFile != null)
                {
                    if (!quiet)
                    {
                        Console.WriteLine($"Writing output to '{outputFile}'...");
                    }

                    metricFile = new XmlTextWriter(outputFile, Encoding.UTF8);
                }
                else
                {
                    metricFile = new XmlTextWriter(Console.OpenStandardOutput(), Console.OutputEncoding);
                }

                MetricsOutputWriter.WriteMetricFile(metricDatas, metricFile);
                if (outputFile == null)
                {
                    await metricFile.WriteStringAsync(Environment.NewLine + Environment.NewLine).ConfigureAwait(false);
                }

                return ErrorCode.None;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                return ErrorCode.WriteException;
            }
            finally
            {
                metricFile?.Close();
            }
        }

        private static bool TryParseOptions(string[] args, out Options options)
        {
            options = new Options();

            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                if (arg is "-h" or "--help")
                {
                    WriteUsage();
                    return false;
                }

                if (arg is "-q" or "--quiet")
                {
                    options.Quiet = true;
                    continue;
                }

                if (arg.StartsWith("--out=", StringComparison.Ordinal))
                {
                    var outputFile = arg["--out=".Length..];
                    if (outputFile.Length == 0)
                    {
                        return InvalidArgument("Option '--out' requires a non-empty value.");
                    }

                    options.OutputFile = outputFile;
                    continue;
                }

                if (arg is "-o" or "--out")
                {
                    if (!TryReadRequiredValue(arg, ref i, args, out var outputFile))
                    {
                        return false;
                    }

                    options.OutputFile = outputFile;
                    continue;
                }

                if (arg.StartsWith("--project=", StringComparison.Ordinal))
                {
                    var project = arg["--project=".Length..];
                    if (project.Length == 0)
                    {
                        return InvalidArgument("Option '--project' requires at least one value.");
                    }

                    options.Projects.Add(project);
                    continue;
                }

                if (arg is "-p" or "--project")
                {
                    if (!TryReadMultiValues(arg, ref i, args, options.Projects))
                    {
                        return false;
                    }

                    continue;
                }

                if (arg.StartsWith("--solution=", StringComparison.Ordinal))
                {
                    var solution = arg["--solution=".Length..];
                    if (solution.Length == 0)
                    {
                        return InvalidArgument("Option '--solution' requires at least one value.");
                    }

                    options.Solutions.Add(solution);
                    continue;
                }

                if (arg is "-s" or "--solution")
                {
                    if (!TryReadMultiValues(arg, ref i, args, options.Solutions))
                    {
                        return false;
                    }

                    continue;
                }

                return InvalidArgument($"Unknown argument '{arg}'.");
            }

            return true;
        }

        private static bool TryReadRequiredValue(string option, ref int index, string[] args, out string value)
        {
            if (index + 1 >= args.Length || IsOption(args[index + 1]))
            {
                value = "";
                return InvalidArgument($"Option '{option}' requires a non-empty value.");
            }

            value = args[++index];
            return true;
        }

        private static bool TryReadMultiValues(string option, ref int index, string[] args, List<string> values)
        {
            var firstValueIndex = index + 1;
            while (index + 1 < args.Length && !IsOption(args[index + 1]))
            {
                values.Add(args[++index]);
            }

            if (index == firstValueIndex - 1)
            {
                return InvalidArgument($"Option '{option}' requires at least one value.");
            }

            return true;
        }

        private static bool IsOption(string arg)
            => arg.StartsWith("-", StringComparison.Ordinal);

        private static bool InvalidArgument(string message)
        {
            Console.WriteLine($"Error: {message}");
            WriteUsage();
            return false;
        }

        private static void WriteUsage()
        {
            Console.WriteLine("Usage: code-metrics [options]");
            Console.WriteLine();
            Console.WriteLine("Options:");
            Console.WriteLine("  -p, --project <path...>    Project(s) to analyze.");
            Console.WriteLine("  -s, --solution <path...>   Solution(s) to analyze.");
            Console.WriteLine("  -o, --out <path>           Metrics results XML output file.");
            Console.WriteLine("  -q, --quiet                Silence all console output other than error reporting.");
            Console.WriteLine("  -h, --help                 Show help.");
        }

        static ErrorCode fileNotExists(string path)
        {
            Console.WriteLine($"Error: File '{path}' does not exist.");
            return ErrorCode.FileNotExists;
        }

        static ErrorCode requiresProjectOrSolution()
        {
            Console.WriteLine($"Error: No project or solution provided.");
            return ErrorCode.RequiresProjectOrSolution;
        }

        static ErrorCode notASolution(string path)
        {
            Console.WriteLine($"Error: File '{path}' is not a solution file.");
            return ErrorCode.NotASolution;
        }

        static ErrorCode notASupportedProject(string path)
        {
            Console.WriteLine($"Error: File '{path}' is not a C# or VB project file.");
            return ErrorCode.NotASupportedProject;
        }

        private static bool IsSolutionFile(string path)
            => path.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) ||
               path.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase);

        private enum ErrorCode
        {
            None,
            Usage,
            FileNotExists,
            RequiresProjectOrSolution,
            NotASolution,
            NotASupportedProject,
            InvalidOutputFile,
            ComputeException,
            WriteException
        }
    }
}
