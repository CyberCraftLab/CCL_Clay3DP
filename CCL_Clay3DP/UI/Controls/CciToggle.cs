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
using Eto.Drawing;
using Eto.Forms;

namespace CCL_Clay3DP.UI.Controls
{
    /// <summary>
    /// A square on/off switch (36×20). Off: input fill + muted knob. On:
    /// soft-accent track + yellow knob slid right. Replaces the stock
    /// <see cref="CheckBox"/> in the Settings dialog (shrinkage, bracing,
    /// base raft, …). Raises <see cref="CheckedChanged"/> on toggle.
    /// </summary>
    public class CciToggle : Drawable
    {
        private bool _checked;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler<EventArgs> CheckedChanged;

        private const int TrackW = 36;
        private const int TrackH = 20;
        private const int Inset = 3;

        public CciToggle(bool isChecked = false)
        {
            _checked = isChecked;
            Size = new Size(TrackW, TrackH);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Enabled && e.Buttons == MouseButtons.Primary)
                Checked = !Checked;
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.AntiAlias = true;
            bool en = Enabled;
            var track = new RectangleF(0, 0, TrackW, TrackH);

            g.FillRectangle(CciTheme.Bg, track);

            // Track
            g.FillRectangle(_checked ? CciTheme.AccentSoft : CciTheme.InputBg, track);
            Color trackBorder = _checked
                ? (en ? CciTheme.Accent : CciTheme.Border)
                : CciTheme.InputBorder;
            using (var pen = CciTheme.HairlinePen(trackBorder))
                g.DrawRectangle(pen, 0.5f, 0.5f, TrackW - 1f, TrackH - 1f);

            // Knob
            int knob = TrackH - Inset * 2;
            float kx = _checked ? (TrackW - Inset - knob) : Inset;
            Color knobColor = _checked
                ? (en ? CciTheme.Accent : CciTheme.Muted)
                : CciTheme.Muted;
            g.FillRectangle(knobColor, new RectangleF(kx, Inset, knob, knob));

            base.OnPaint(e);
        }
    }
}
