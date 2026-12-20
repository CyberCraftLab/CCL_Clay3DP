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
using System.Linq;

namespace CCL_Clay3DP.RoboDK
{
    /// <summary>What RoboDK made of the frames, known only some time after
    /// they were sent.</summary>
    public class SendResult
    {
        /// <summary>Null when the program covers the whole toolpath.</summary>
        public string Problem { get; private set; }

        public bool ProgramReady => Problem == null;

        // Written by the script in RoboDKSubprocess.
        private const string Marker = "RESULT ";
        private const string Failed = "failed: ";

        /// <summary>True once the script has written its result.</summary>
        public static bool IsIn(string log)
        {
            int start = log.LastIndexOf("\n" + Marker, StringComparison.Ordinal);
            return start >= 0 && log.IndexOf('\n', start + 1) >= 0;
        }

        public static SendResult FromLog(int exitCode, string log)
        {
            var lines = (log ?? "").Split('\n').Select(l => l.Trim())
                .Where(l => l.Length > 0).ToList();
            string result = lines
                .LastOrDefault(l => l.StartsWith(Marker, StringComparison.Ordinal))
                ?.Substring(Marker.Length);
            if (result == null) // the script did not even start
                result = Failed + (lines.LastOrDefault() ?? $"no details (code {exitCode})");
            if (result.StartsWith(Failed, StringComparison.Ordinal))
                return new SendResult
                {
                    Problem = "The transfer to RoboDK failed: "
                        + result.Substring(Failed.Length),
                };

            switch (result)
            {
                case "ready":
                    return new SendResult();
                case "incomplete":
                    return new SendResult
                    {
                        Problem = "The program in RoboDK is incomplete: the robot " +
                                  "can't follow the whole toolpath. Don't print it.",
                    };
                default:
                    return new SendResult
                    {
                        Problem = "RoboDK could not create a program. Most likely the " +
                                  "robot can't reach the start of the toolpath.",
                    };
            }
        }
    }
}
