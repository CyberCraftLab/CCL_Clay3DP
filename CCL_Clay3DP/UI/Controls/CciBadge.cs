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

namespace CCL_Clay3DP.UI.Controls
{
    /// <summary>
    /// A small square pill: uppercase tracked micro-label inside a hairline
    /// box. Used for the "Alpha 1.2" version tag, risk-zone counts, and
    /// status chips. Auto-sizes to its text.
    ///
    /// Color follows <see cref="Kind"/>: the text and border take the kind's
    /// color, on a faint tint of the same. Yellow is reserved for
    /// <see cref="BadgeKind.Warning"/> (the version tag); green/red are
    /// status only.
    /// </summary>
    public class CciBadge : Drawable
    {
        public enum BadgeKind { Warning, Neutral, Success, Danger }

        private readonly BadgeKind _kind;
        private readonly string _text;

        private const int PadX = 6;
        private const int PadY = 3;
        private const int FontSize = 9;
        private const float Em = 0.10f;

        public CciBadge(string text, BadgeKind kind = BadgeKind.Neutral)
        {
            _text = (text ?? string.Empty).ToUpperInvariant();
            _kind = kind;

            var font = CciTheme.Sans(FontSize, CciTheme.CciWeight.Medium);
            float tracking = CciDraw.Tracking(FontSize, Em);
            var size = CciDraw.MeasureTracked(font, _text, tracking);
            Size = new Size(
                (int)System.Math.Ceiling(size.Width) + PadX * 2,
                (int)System.Math.Ceiling(size.Height) + PadY * 2);
        }

        private Color KindColor
        {
            get
            {
                switch (_kind)
                {
                    case BadgeKind.Warning: return CciTheme.Accent;
                    case BadgeKind.Success: return CciTheme.Success;
                    case BadgeKind.Danger: return CciTheme.Danger;
                    default: return CciTheme.Muted;
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.AntiAlias = true;
            var full = new RectangleF(0, 0, Width, Height);

            g.FillRectangle(CciTheme.Bg, full);

            Color c = KindColor;
            // Faint fill: the kind color at low alpha (neutral stays flat).
            if (_kind != BadgeKind.Neutral)
                g.FillRectangle(new Color(c.R, c.G, c.B, 0.12f), full);

            // Hairline border at the kind color, half strength.
            using (var pen = new Pen(new Color(c.R, c.G, c.B, 0.5f), CciTheme.HairlineWidth))
                g.DrawRectangle(pen, 0.5f, 0.5f, Width - 1f, Height - 1f);

            var font = CciTheme.Sans(FontSize, CciTheme.CciWeight.Medium);
            float tracking = CciDraw.Tracking(FontSize, Em);
            CciDraw.DrawTrackedCentered(g, font, c, full, _text, tracking);

            base.OnPaint(e);
        }
    }
}
