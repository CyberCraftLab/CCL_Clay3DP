// Copyright 2026 CyberCraft Lab, OTH Regensburg, Prof. Christophe Barlieb
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CCL_Clay3DP.Tests;

namespace CCL_Clay3DP.RhinoTests
{
    /// <summary>
    /// Started by the user, this runs every group of checks in its own hidden
    /// Rhino, several at a time, and reports. Started with "--group", it is one
    /// of those Rhinos.
    ///
    /// Nothing is sent to RoboDK, and the settings and temporary files live in
    /// a folder that is deleted at the end.
    /// </summary>
    internal static class Program
    {
        private const int AtOnce = 6;
        private const int TimeoutSeconds = 120;

        private static string _rhino;

        [STAThread]
        private static int Main(string[] args)
        {
            _rhino = (string)Microsoft.Win32.Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\SOFTWARE\McNeel\Rhinoceros\8.0\Install", "Path", null);
            if (_rhino == null || !File.Exists(Path.Combine(_rhino, "RhinoCommon.dll")))
            {
                Console.Error.WriteLine("Rhino 8 was not found; these checks need it.");
                return 2;
            }

            if (args.Length == 3 && args[0] == "--group")
                return RunInsideRhino(args[1], args[2]);
            if (args.Length == 0 || (args.Length == 1 && args[0] == "--accept"))
                return RunAll(accept: args.Length == 1);

            Console.Error.WriteLine("Usage: dotnet run [--accept]\n" +
                "  --accept  save today's toolpaths as the new reference");
            return 2;
        }

        private static int RunAll(bool accept)
        {
            var time = Stopwatch.StartNew();
            string work = Path.Combine(Path.GetTempPath(),
                "ccl_clay3dp_rhinotests_" + Guid.NewGuid().ToString("N"));
            var groups = ToolpathTests.Groups.Concat(WorkflowTests.Groups).ToArray();
            Console.WriteLine($"Running {groups.Length} groups of checks in hidden Rhinos...");

            int failed = 0;
            var toolpaths = new Dictionary<string, string>();
            try
            {
                Parallel.ForEach(groups,
                    new ParallelOptions { MaxDegreeOfParallelism = AtOnce },
                    group =>
                    {
                        string folder = Path.Combine(work, group);
                        string problem = RunChild(group, folder, out string summary);
                        string toolpathFile = Path.Combine(folder, "toolpaths.txt");
                        lock (toolpaths)
                        {
                            if (File.Exists(toolpathFile))
                                toolpaths[group] = File.ReadAllText(toolpathFile);
                            if (problem != null) failed++;
                            Console.WriteLine(problem == null
                                ? $"  ok      {group} ({summary})"
                                : $"  FAILED  {group}\n{problem}");
                        }
                    });
            }
            finally
            {
                try { Directory.Delete(work, true); }
                catch (IOException ex) { Console.WriteLine($"Could not delete {work}: {ex.Message}"); }
            }

            if (failed == 0)
            {
                string now = string.Concat(
                    ToolpathTests.Groups.Select(g => toolpaths[g])).Replace("\r\n", "\n");
                if (accept)
                {
                    File.WriteAllText(Reference.File, (Reference.Header + now).Replace("\n", "\r\n"));
                    Console.WriteLine($"Saved as the new reference: {Reference.File}\n" +
                        "Look at what changed (git diff) before you commit it.");
                }
                else
                {
                    var changes = Reference.Compare(File.ReadAllText(Reference.File), now);
                    if (changes.Count > 0)
                    {
                        failed++;
                        Console.WriteLine($"  FAILED  {changes.Count} toolpath values differ from the reference");
                        foreach (string change in changes.Take(30)) Console.WriteLine(change);
                        if (changes.Count > 30) Console.WriteLine($"    ... {changes.Count - 30} more");
                        Console.WriteLine("If you meant to change them: dotnet run --accept");
                    }
                    else Console.WriteLine("  ok      toolpaths match the reference");
                }
            }

            Console.WriteLine($"{(failed == 0 ? "ALL PASSED" : "FAILED")} in {time.Elapsed.TotalSeconds:0} s");
            return failed == 0 ? 0 : 1;
        }

        /// <summary>Null when the group passed, otherwise what went wrong.</summary>
        private static string RunChild(string group, string folder, out string summary)
        {
            summary = null;
            Directory.CreateDirectory(folder);
            var start = new ProcessStartInfo(
                Assembly.GetExecutingAssembly().Location, $"--group \"{group}\" \"{folder}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            // The frames file for RoboDK has a fixed name in the temp folder.
            start.EnvironmentVariables["TEMP"] = folder;
            start.EnvironmentVariables["TMP"] = folder;

            using (var process = Process.Start(start))
            {
                // Rhino prints a lot; read it all so it can't block.
                var output = process.StandardOutput.ReadToEndAsync();
                var errors = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(TimeoutSeconds * 1000))
                {
                    process.Kill();
                    process.WaitForExit();
                    return $"    stopped after {TimeoutSeconds} s, probably waiting for an answer";
                }
                Task.WaitAll(output, errors);

                string report = Path.Combine(folder, "report.txt");
                if (!File.Exists(report))
                    return $"    Rhino ended early (code {process.ExitCode})\n{errors.Result}";
                string[] lines = File.ReadAllLines(report);
                summary = lines[0];
                return process.ExitCode == 0 && lines.Length == 1 ? null
                    : string.Join("\n", lines.Skip(1).DefaultIfEmpty($"    ended with code {process.ExitCode}"));
            }
        }

        // ---- inside one of the hidden Rhinos ------------------------------

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern bool SetDllDirectory(string path);

        private static int RunInsideRhino(string group, string folder)
        {
            SetDllDirectory(_rhino);
            Environment.SetEnvironmentVariable(
                "PATH", _rhino + ";" + Environment.GetEnvironmentVariable("PATH"));
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
                new[] { _rhino, Path.Combine(_rhino, "netfx") }
                    .Select(d => Path.Combine(d, new AssemblyName(e.Name).Name + ".dll"))
                    .Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
            return RunGroup(group, folder);
        }

        // Separate, because it needs RhinoCommon: .NET looks for it as soon as
        // a method that mentions it is started.
        private static int RunGroup(string group, string folder)
        {
            using (new Rhino.Runtime.InProcess.RhinoCore(
                new[] { "/nosplash", "/safemode" }, Rhino.Runtime.InProcess.WindowStyle.NoWindow))
            {
                // Numbers in messages must not depend on the Windows language.
                Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
                Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;
                SettingsFolder.Redirect(folder);

                var check = new Check();
                try
                {
                    if (ToolpathTests.Groups.Contains(group))
                        File.WriteAllText(Path.Combine(folder, "toolpaths.txt"),
                            ToolpathTests.Run(group, check));
                    else
                        WorkflowTests.Run(group, check, folder);
                }
                catch (Exception ex)
                {
                    check.Fail((ex as TargetInvocationException)?.InnerException ?? ex);
                }
                File.WriteAllText(Path.Combine(folder, "report.txt"), check.Report(), Encoding.UTF8);
                return check.Failed ? 1 : 0;
            }
        }
    }
}
