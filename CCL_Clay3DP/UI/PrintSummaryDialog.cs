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

using System.Globalization;
using Eto.Drawing;
using Eto.Forms;
using CCL_Clay3DP.Analysis;
using CCL_Clay3DP.Models;

namespace CCL_Clay3DP.UI
{
    /// <summary>Run all's last step: shows what will be printed and lets the
    /// user decide whether it goes to RoboDK.</summary>
    internal static class PrintSummaryDialog
    {
        /// <summary>True when the user chose Send to RoboDK.</summary>
        public static bool ConfirmSend(PrintSummary summary, RobotSettings robot)
        {
            const int WrapWidth = 380;
            var dlg = new Dialog<bool>
            {
                Title = "CCL_Clay3DP — Ready to send?",
                Size = new Size(440, 370),
                Resizable = false,
            };

            var size = summary.PartSize;
            string layers = summary.PartLayers.ToString();
            if (summary.BaseLayers > 0) layers += $" + {summary.BaseLayers} base";
            string time = summary.PrintTime.HasValue
                ? $"at least {PrintSummary.FormatTime(summary.PrintTime.Value)}, at {robot.FeedRate:0.#} mm/s"
                : "unknown";

            var facts = new TableLayout
            {
                Spacing = new Size(16, 6),
                Rows =
                {
                    Fact("Part size", $"{size.X:0.#} × {size.Y:0.#} × {size.Z:0.#} mm"),
                    Fact("Layers", layers),
                    Fact("Toolpath", (summary.ToolpathLengthMm / 1000).ToString("0.0", CultureInfo.CurrentCulture) + " m"),
                    Fact("Print time", time),
                    Fact("Nozzle", $"{robot.NozzleTool}, S{robot.SpindleSpeed:0}"),
                },
            };

            bool warn = summary.Warnings.Count > 0;
            var warnings = new Label
            {
                Text = warn ? "Check first:\n" + string.Join("\n", summary.Warnings) : "No warnings.",
                Wrap = WrapMode.Word,
                Width = WrapWidth,
            };
            if (warn) warnings.Font = new Font(SystemFont.Bold);

            var note = new Label
            {
                Text = "Nothing has been sent yet. If you close this, the toolpath stays " +
                       "in Rhino and you can send it later.",
                Wrap = WrapMode.Word,
                Width = WrapWidth,
            };

            var send = new Button { Text = "Send to RoboDK" };
            send.Click += (s, e) => dlg.Close(true);
            var close = new Button { Text = "Close" };
            close.Click += (s, e) => dlg.Close(false);
            dlg.DefaultButton = close; // safe default — Enter and Esc send nothing
            dlg.AbortButton = close;

            dlg.Content = new TableLayout
            {
                Spacing = new Size(0, 14),
                Padding = new Padding(20),
                Rows =
                {
                    new TableRow(facts),
                    new TableRow(warnings),
                    new TableRow(note),
                    null, // soak leftover vertical space
                    new TableRow(new TableLayout
                    {
                        Spacing = new Size(8, 0),
                        Rows = { new TableRow(null, close, send) },
                    }),
                },
            };

            BuildVolumeDialog.CenterOnActiveScreen(dlg);
            return dlg.ShowModal();
        }

        private static TableRow Fact(string name, string value) =>
            new TableRow(
                new Label { Text = name },
                new TableCell(new Label { Text = value, Font = new Font(SystemFont.Bold) }, true));
    }
}
