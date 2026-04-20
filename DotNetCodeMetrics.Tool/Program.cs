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
using CommandLine;

#nullable enable
namespace DotNetCodeMetrics.Tool
{
    internal sealed class Program
    {
        public class Options
        {
            [Option('p', "project", Required = false, HelpText = "Project(s) to analyze.")]
            public IEnumerable<string>? Projects { get; set; }

            [Option('s', "solution", Required = false, HelpText = "Solution(s) to analyze.")]
            public IEnumerable<string>? Solutions { get; set; }

            [Option('o', "out", Required = false, HelpText = "Metrics results XML output file.")]
            public string? OutputFile { get; set; }

            [Option('q', "quiet", Required = false, Default = false, HelpText = "Silence all console output other than error reporting.")]
            public bool Quiet { get; set; }
        }

        public static int Main(string[] args)
        {
            using var tokenSource = new CancellationTokenSource();
            Console.CancelKeyPress += delegate
            {
                tokenSource.Cancel();
            };

            var parser = new Parser(with =>
            {
                with.CaseInsensitiveEnumValues = true;
                with.HelpWriter = Console.Out;
            });

            return parser.ParseArguments<Options>(args)
                .MapResult(
                    options => RunAsync(options, tokenSource.Token).GetAwaiter().GetResult(),
                    _ => (int)ErrorCode.Usage);
        }

        private static async Task<int> RunAsync(Options options, CancellationToken cancellationToken)
        {
            var projectsOrSolutions = new List<string>();

            if (options.Projects != null)
            {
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
            }

            if (options.Solutions != null)
            {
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
