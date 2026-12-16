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
    /// A flat, square CCI button. Eto's stock <see cref="Button"/> can't do
    /// the look cross-platform (square corners, ink fill, 3px accent
    /// underbar, uppercase + tracking), so this paints it on a Drawable and
    /// raises its own <see cref="Click"/> event.
    ///
    /// Two kinds:
    ///   • <b>Primary</b> — light-ink fill, dark uppercase label, 3px yellow
    ///     accent underbar along the bottom (the workflow's main actions).
    ///   • <b>Ghost</b> — transparent fill, hairline border, light label;
    ///     a subtle surface fill on hover (secondary actions).
    /// </summary>
    public class CciButton : Drawable
    {
        public enum ButtonKind { Primary, Ghost }

        public ButtonKind Kind { get; set; }

        private string _text;
        public string Text
        {
            get { return _text; }
            set { _text = value ?? string.Empty; Invalidate(); }
        }

        /// <summary>Raised on a primary mouse click while enabled.</summary>
        public event EventHandler<EventArgs> Click;

        private bool _hover;
        private bool _pressed;

        // Block buttons are a fixed height; width follows the layout cell.
        private const int DefaultHeight = 34;

        public CciButton(string text = "", ButtonKind kind = ButtonKind.Ghost)
        {
            _text = text ?? string.Empty;
            Kind = kind;
            Height = DefaultHeight;
        }

        protected override void OnMouseEnter(MouseEventArgs e)
        {
            _hover = true; Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            _hover = false; _pressed = false; Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Enabled && e.Buttons == MouseButtons.Primary)
            {
                _pressed = true; Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool inside = new RectangleF(0, 0, Width, Height).Contains(e.Location);
            if (Enabled && _pressed && inside && e.Buttons == MouseButtons.Primary)
                Click?.Invoke(this, EventArgs.Empty);
            _pressed = false; Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.AntiAlias = true;
            bool en = Enabled;
            var full = new RectangleF(0, 0, Width, Height);

            // Opaque backing so translucent fills composite predictably.
            g.FillRectangle(CciTheme.Bg, full);

            var font = CciTheme.Sans(11, CciTheme.CciWeight.Medium);
            float tracking = CciDraw.Tracking(11, 0.07f);
            string label = (_text ?? string.Empty).ToUpperInvariant();

            if (Kind == ButtonKind.Primary)
            {
                // Fill (light ink), dimmed when disabled / pressed.
                Color fill = !en ? CciTheme.SurfaceAltSolid
                            : _pressed ? CciTheme.Muted
                            : CciTheme.Primary;
                g.FillRectangle(fill, full);

                // Accent underbar — the signature CCI primary detail.
                var bar = new RectangleF(0, Height - CciTheme.Underbar,
                                         Width, CciTheme.Underbar);
                g.FillRectangle(en ? CciTheme.Accent : CciTheme.Border, bar);

                // Dark label, centered in the area above the underbar.
                var textArea = new RectangleF(0, 0, Width, Height - CciTheme.Underbar);
                Color ink = en ? CciTheme.OnAccent : CciTheme.Muted;
                CciDraw.DrawTrackedCentered(g, font, ink, textArea, label, tracking);
            }
            else // Ghost
            {
                if (en && _hover)
                    g.FillRectangle(CciTheme.SurfaceAlt, full);

                Color border = en ? (_hover ? CciTheme.InputBorder : CciTheme.Border)
                                   : CciTheme.Border;
                using (var pen = CciTheme.HairlinePen(border))
                    g.DrawRectangle(pen, 0.5f, 0.5f, Width - 1f, Height - 1f);

                Color ink = en ? CciTheme.Heading : CciTheme.Muted;
                CciDraw.DrawTrackedCentered(g, font, ink, full, label, tracking);
            }

            base.OnPaint(e);
        }
    }
}
