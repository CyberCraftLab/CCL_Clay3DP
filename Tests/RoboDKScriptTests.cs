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
using System.Diagnostics;
using System.IO;
using System.Reflection;
using CCL_Clay3DP.Models;
using CCL_Clay3DP.RoboDK;
using Xunit;

namespace CCL_Clay3DP.Tests
{
    public class RoboDKScriptTests
    {
        // Send to RoboDK writes a Python script. A stray quote or brace in it
        // only shows up when someone sends a part, so let Python read it here.
        [Theory]
        [InlineData("3DP", @"C:\stations\cell.rdk")]
        [InlineData("Anna's \"vase\" {1}", @"C:\it's here\new\ünï\cell.rdk")]
        [InlineData("", "")]
        public void ScriptIsValidPython(string project, string station)
        {
            var robot = new RobotSettings
            {
                RoboDKProjectName = project,
                RoboDKStationTemplatePath = station,
            };
            string script = Generate(@"C:\temp\it's\frames.json", @"C:\RoboDK\Python", robot);

            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllText(path, script);
                AssertPythonCanRead(path);
            }
            finally
            {
                File.Delete(path);
            }
        }

        // The answers were measured with RoboDK 6: 1.0 for a good path, -2 and a
        // program that stops partway when the robot can't reach all of it, -5
        // and no program when it can't reach the start.
        [Theory]
        [InlineData("1.0", "True", null)]
        [InlineData("-2.0", "True", "incomplete")]
        [InlineData("0.63", "True", "incomplete")]
        [InlineData("-5.0", "False", "could not create a program")]
        [InlineData("1/0", "True", "failed: ZeroDivisionError")]
        public void ResultIsWhatRoboDKAnswers(string status, string created, string problem)
        {
            string folder = Path.Combine(
                Path.GetTempPath(), "ccl_clay3dp_tests_" + Guid.NewGuid().ToString("N"));
            try
            {
                // Just enough of RoboDK's library for the script to run.
                string library = Path.Combine(folder, "robodk");
                Directory.CreateDirectory(library);
                File.WriteAllText(Path.Combine(library, "__init__.py"), "");
                File.WriteAllText(Path.Combine(library, "robomath.py"), "");
                File.WriteAllText(Path.Combine(library, "robolink.py"), $@"
def __getattr__(name): return name
class Item:
    item = 1
    def __init__(self, valid=True): self.valid = valid
    def Valid(self): return self.valid
    def Name(self): return 'item'
    def Parent(self): return self
    def setMachiningParameters(self, *args): return Item({created}), {status}
    def __getattr__(self, name): return lambda *args, **more: None
class Robolink(Item):
    def __init__(self, robodk_path=None): self.valid = True
    def Item(self, *args): return Item()
    def AddCurve(self, *args, **more): return Item()
");
                string frames = Path.Combine(folder, "frames.json");
                File.WriteAllText(frames, "{\"points\": [[0,0,0,0,0,1],[1,0,0,0,0,1]]}");
                string script = Path.Combine(folder, "send.py");
                File.WriteAllText(script, Generate(frames, folder, new RobotSettings()));

                int exitCode = RunPython($"-I \"{script}\"", out string log);
                Assert.True(SendResult.IsIn(log), log);
                var result = SendResult.FromLog(exitCode, log);
                if (problem == null) Assert.Null(result.Problem);
                else Assert.Contains(problem, result.Problem);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void ResultIsAProblemWhenTheLogIsEmpty() =>
            Assert.False(SendResult.FromLog(0, "").ProgramReady);

        private static string Generate(string frames, string library, RobotSettings robot) =>
            (string)typeof(RoboDKSubprocess).GetMethod(
                "GenerateScript", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] { frames, library, robot });

        private static void AssertPythonCanRead(string path)
        {
            int exitCode = RunPython(
                "-I -c \"import ast,sys; " +
                "ast.parse(open(sys.argv[1], encoding='utf-8').read())\" " +
                $"\"{path}\"", out string output);
            Assert.True(exitCode == 0, output);
        }

        private static int RunPython(string arguments, out string output)
        {
            using (var python = Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe", // like the plugin: both outputs in one log
                Arguments = $"/c \"python {arguments} 2>&1\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            }))
            {
                output = python.StandardOutput.ReadToEnd();
                python.WaitForExit();
                return python.ExitCode;
            }
        }
    }
}
