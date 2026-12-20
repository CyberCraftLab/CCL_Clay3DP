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
            var generate = typeof(RoboDKSubprocess).GetMethod(
                "GenerateScript", BindingFlags.NonPublic | BindingFlags.Static);
            string script = (string)generate.Invoke(
                null, new object[] { @"C:\temp\it's\frames.json", @"C:\RoboDK\Python", robot });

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

        private static void AssertPythonCanRead(string path)
        {
            using (var python = Process.Start(new ProcessStartInfo
            {
                FileName = "python",
                Arguments = "-I -c \"import ast,sys; " +
                            "ast.parse(open(sys.argv[1], encoding='utf-8').read())\" " +
                            $"\"{path}\"",
                UseShellExecute = false,
                RedirectStandardError = true,
                CreateNoWindow = true,
            }))
            {
                string error = python.StandardError.ReadToEnd();
                python.WaitForExit();
                Assert.True(python.ExitCode == 0, error);
            }
        }
    }
}
