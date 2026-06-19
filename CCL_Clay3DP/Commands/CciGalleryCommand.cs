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

// =====================================================================
// THROWAWAY — design scaffolding, not a shipping feature.
// `CciGallery` opens a dialog that shows the in-progress Cci* controls so
// they can be eyeballed inside Rhino during the CCI window redesign
// (feature/cci-window-redesign). Delete this file before the redesign
// branch is merged.
// =====================================================================

using System;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.Commands;
using CCL_Clay3DP.UI;
using CCL_Clay3DP.UI.Controls;

namespace CCL_Clay3DP.Commands
{
    public class CciGalleryCommand : Rhino.Commands.Command
    {
        public override string EnglishName => "CciGallery";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            // Parentless ShowModal centers on the active screen.
            using (var dlg = new CciGalleryDialog())
                dlg.ShowModal();
            return Result.Success;
        }
    }

    /// <summary>Throwaway preview surface for the Slice 1 controls.</summary>
    internal class CciGalleryDialog : Dialog
    {
        private readonly Label _event;

        public CciGalleryDialog()
        {
            Title = "CCI Control Gallery — preview";
            BackgroundColor = CciTheme.Bg;
            Padding = new Padding(CciTheme.Space4);
            Resizable = true;
            MinimumSize = new Size(440, 520);

            _event = new Label
            {
                Text = "event: —",
                TextColor = CciTheme.Muted,
                Font = CciTheme.Mono(11),
            };

            // ---- Buttons ----
            var primary = new CciButton("Send to RoboDK", CciButton.ButtonKind.Primary)
            { Width = 200 };
            primary.Click += (s, e) => Note("primary clicked");

            var ghost = new CciButton("Run all", CciButton.ButtonKind.Ghost)
            { Width = 130 };
            ghost.Click += (s, e) => Note("ghost clicked");

            var disabled = new CciButton("Locked", CciButton.ButtonKind.Primary)
            { Width = 120, Enabled = false };

            var buttonRow = HRow(primary, ghost, disabled);

            // ---- Segmented (solid) ----
            var mode = new CciSegmented(new[] { "Spiral slice", "Layer slice" });
            mode.SelectionChanged += (s, e) => Note("mode → " + mode.SelectedText);

            var channel = new CciSegmented(new[] { "Clay", "Robot", "Both" });
            channel.SelectionChanged += (s, e) => Note("channel → " + channel.SelectedText);

            // ---- Preset chips ----
            var chips = new CciSegmented(
                new[] { "Porcelain", "Stoneware", "Earthenware" },
                CciSegmented.SegStyle.Chips, selected: 1);
            chips.SelectionChanged += (s, e) => Note("preset → " + chips.SelectedText);

            // ---- Badges ----
            var badgeRow = HRow(
                new CciBadge("Alpha 1.2", CciBadge.BadgeKind.Warning),
                new CciBadge("Done", CciBadge.BadgeKind.Success),
                new CciBadge("3 risk zones", CciBadge.BadgeKind.Danger),
                new CciBadge("Idle", CciBadge.BadgeKind.Neutral));

            // ---- Card ----
            var card = new CciCard
            {
                Content = new StackLayout
                {
                    Orientation = Orientation.Vertical,
                    Spacing = CciTheme.Space1,
                    Items =
                    {
                        Eyebrow("CLAY MATERIAL"),
                        new Label
                        {
                            Text = "Stoneware",
                            TextColor = CciTheme.Heading,
                            Font = CciTheme.Sans(14, CciTheme.CciWeight.Semibold),
                        },
                        new Label
                        {
                            Text = "⌀3.0mm  ·  35° max  ·  +12% shrink",
                            TextColor = CciTheme.Muted,
                            Font = CciTheme.Mono(11),
                        },
                    },
                },
            };

            var close = new CciButton("Close", CciButton.ButtonKind.Ghost) { Width = 100 };
            close.Click += (s, e) => Close();

            Content = new StackLayout
            {
                Orientation = Orientation.Vertical,
                Spacing = CciTheme.SectionGap,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Items =
                {
                    TitleLabel("CCI Control Gallery"),
                    Eyebrow("BUTTONS"),
                    buttonRow,
                    Eyebrow("SEGMENTED · MODE / CHANNEL"),
                    mode,
                    channel,
                    Eyebrow("PRESET CHIPS"),
                    chips,
                    Eyebrow("BADGES"),
                    badgeRow,
                    Eyebrow("CARD"),
                    card,
                    Eyebrow("EVENTS"),
                    _event,
                    new StackLayoutItem(null, true), // spring
                    HRow(close),
                },
            };
        }

        private void Note(string msg)
        {
            _event.Text = "event: " + msg;
            RhinoApp.WriteLine("[CciGallery] " + msg);
        }

        private static Label TitleLabel(string text) => new Label
        {
            Text = text,
            TextColor = CciTheme.Heading,
            Font = CciTheme.Sans(15, CciTheme.CciWeight.Semibold),
        };

        private static Label Eyebrow(string text) => new Label
        {
            Text = text,
            TextColor = CciTheme.Muted,
            Font = CciTheme.Sans(10, CciTheme.CciWeight.Medium),
        };

        private static StackLayout HRow(params Control[] controls)
        {
            var row = new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = CciTheme.Space2,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            foreach (var c in controls)
                row.Items.Add(c);
            return row;
        }
    }
}
