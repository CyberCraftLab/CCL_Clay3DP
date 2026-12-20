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

using Eto.Drawing;
using Eto.Forms;
using CCL_Clay3DP.Analysis;

namespace CCL_Clay3DP.UI
{
    /// <summary>
    /// Build-volume warnings. Before slicing the user may cancel or continue;
    /// after slicing it is information only, because the panel then blocks
    /// Send to RoboDK until a slice fits.
    /// </summary>
    internal static class BuildVolumeDialog
    {
        public static bool ConfirmSlice(BuildVolumeCheck.Overflow ov)
        {
            return Show(
                bodyIntro:
                    "The selected geometry (after auto-translate and " +
                    "shrinkage compensation, if enabled) extends past the " +
                    "configured build volume:",
                overflow: ov,
                bodyOutro:
                    "Slicing will produce a toolpath that won't fit. Send " +
                    "to RoboDK will be blocked even if you continue.\n\n" +
                    "Adjust the build volume, the part position, or the " +
                    "shrinkage % to fix.",
                offerContinue: true);
        }

        public static void NotifySendBlocked(BuildVolumeCheck.Overflow ov)
        {
            Show(
                bodyIntro:
                    "The completed toolpath (skirt + base + part) extends " +
                    "past the configured build volume:",
                overflow: ov,
                bodyOutro:
                    "The slice has been baked so you can inspect where it " +
                    "overflows in Rhino, but Send to RoboDK is blocked — " +
                    "the robot would crash. Re-slice after adjusting the " +
                    "build volume, the part position, or the shrinkage %.",
                offerContinue: false);
        }

        /// <summary>
        /// Shared modal warning dialog. Red bold "W A R N I N G !" header,
        /// the per-axis overflow description in monospace, and either
        /// {Cancel, Continue Anyway} (offerContinue=true, returns true on
        /// continue) or just {OK} (offerContinue=false, always returns true).
        /// </summary>
        private static bool Show(
            string bodyIntro,
            BuildVolumeCheck.Overflow overflow,
            string bodyOutro,
            bool offerContinue)
        {
            // Layout strategy:
            //   - Set explicit Width on the wrap-mode labels so they wrap
            //     at a known width (no monitor-wide blowup from long
            //     single-line text).
            //   - Set an explicit Size that fits the worst-case content
            //     (4-axis overflow + longest outro) plus the button row.
            //     Auto-height didn't reliably fit the buttons on Windows
            //     with the wrapped labels — they got clipped at the bottom.
            //   - Resizable=false so the size is exact.
            const int LabelWrapWidth = 400;

            var dlg = new Dialog<bool>
            {
                Title = "CCL_Clay3DP — Build volume exceeded",
                // 400 fits the worst case (4-axis overflow + longest
                // outro + button row + padding) with the null soaker
                // keeping buttons at natural height.
                Size = new Size(460, 400),
                Resizable = false,
            };

            var headerLabel = new Label
            {
                Text = "W A R N I N G !",
                TextColor = Colors.Red,
                Font = new Font(SystemFont.Bold, 16),
                TextAlignment = TextAlignment.Center,
            };

            var introLabel = new Label
            {
                Text = bodyIntro,
                Wrap = WrapMode.Word,
                Width = LabelWrapWidth,
            };

            var overflowLabel = new Label
            {
                Text = overflow.Describe(),
                Font = new Font(FontFamilies.Monospace, 10),
            };

            var outroLabel = new Label
            {
                Text = bodyOutro,
                Wrap = WrapMode.Word,
                Width = LabelWrapWidth,
            };

            TableLayout buttonRow;
            if (offerContinue)
            {
                var continueBtn = new Button { Text = "Continue anyway" };
                continueBtn.Click += (s, e) => dlg.Close(true);
                var cancelBtn = new Button { Text = "Cancel" };
                cancelBtn.Click += (s, e) => dlg.Close(false);

                dlg.DefaultButton = cancelBtn;  // safe default — Enter cancels
                dlg.AbortButton = cancelBtn;    // Esc cancels

                buttonRow = new TableLayout
                {
                    Spacing = new Size(8, 0),
                    Rows = { new TableRow(null, cancelBtn, continueBtn) },
                };
            }
            else
            {
                var okBtn = new Button { Text = "OK" };
                okBtn.Click += (s, e) => dlg.Close(true);

                dlg.DefaultButton = okBtn;
                dlg.AbortButton = okBtn;

                buttonRow = new TableLayout
                {
                    Spacing = new Size(8, 0),
                    Rows = { new TableRow(null, okBtn) },
                };
            }

            // Layout note: Eto's TableLayout scales the LAST non-null
            // row vertically by default — without the null spacer, the
            // button row absorbed all leftover space and the buttons
            // ballooned to ~100px tall. The null row sits between the
            // outro and the buttons so it eats the slack instead, and
            // buttons stay at their natural height.
            dlg.Content = new TableLayout
            {
                Spacing = new Size(0, 12),
                Padding = new Padding(20),
                Rows =
                {
                    new TableRow(headerLabel),
                    new TableRow(introLabel),
                    new TableRow(overflowLabel),
                    new TableRow(outroLabel),
                    null, // soak leftover vertical space
                    new TableRow(buttonRow),
                },
            };

            // ShowModal() alone does NOT center on the screen — Eto on
            // Windows lets the OS use a default placement (typically near
            // the parent app's top-left). We compute the centered position
            // explicitly from the active screen's bounds.
            CenterOnActiveScreen(dlg);
            return dlg.ShowModal();
        }

        /// <summary>
        /// Position a window at the centre of whichever screen the mouse
        /// cursor is currently on (so multi-monitor users get the dialog
        /// where they're looking, not on the primary display). Falls back
        /// to PrimaryScreen if Mouse.Position isn't on any known screen.
        /// Defensive: any layout math failure just leaves the dialog at
        /// its default location rather than blocking the popup.
        ///
        /// Convention for ALL panel-originated popups: never anchor to
        /// the docked panel — when it's narrow or against a screen edge
        /// the popup gets clipped. For custom Dialog&lt;T&gt;, call this
        /// helper before ShowModal() (no parent). For MessageBox.Show,
        /// drop the parent argument — the OS-default placement on
        /// Windows centres it on screen for parentless calls.
        /// </summary>
        internal static void CenterOnActiveScreen(Window dlg)
        {
            try
            {
                Screen screen = null;
                try { screen = Screen.FromPoint(Mouse.Position); }
                catch { /* FromPoint not available on all platforms */ }
                if (screen == null) screen = Screen.PrimaryScreen;
                if (screen == null) return;

                var bounds = screen.Bounds;
                var size = dlg.Size;
                dlg.Location = new Point(
                    (int)(bounds.X + (bounds.Width - size.Width) / 2),
                    (int)(bounds.Y + (bounds.Height - size.Height) / 2));
            }
            catch
            {
                // Centering is cosmetic — never let it throw.
            }
        }
    }
}
