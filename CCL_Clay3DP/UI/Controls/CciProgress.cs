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
    /// A thin determinate progress bar: input-fill track, yellow accent
    /// fill. Shown under step 01 while slicing; the panel mirrors the
    /// slicer's percent into <see cref="Value"/> (0..1). The "Slicing… 62%"
    /// caption is a separate mono label, not part of this control.
    /// </summary>
    public class CciProgress : Drawable
    {
        private double _value;

        /// <summary>Progress in 0..1 (clamped).</summary>
        public double Value
        {
            get { return _value; }
            set
            {
                double v = value < 0 ? 0 : (value > 1 ? 1 : value);
                if (Math.Abs(v - _value) < 1e-6) return;
                _value = v;
                Invalidate();
            }
        }

        private const int BarHeight = 6;

        public CciProgress()
        {
            Height = BarHeight;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var track = new RectangleF(0, 0, Width, Height);

            g.FillRectangle(CciTheme.Bg, track);
            g.FillRectangle(CciTheme.InputBg, track);

            float w = (float)(Width * _value);
            if (w > 0)
                g.FillRectangle(CciTheme.Accent, new RectangleF(0, 0, w, Height));

            base.OnPaint(e);
        }
    }
}
