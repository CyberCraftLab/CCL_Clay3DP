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
using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;

namespace CCL_Clay3DP.UI.Controls
{
    /// <summary>
    /// A single-select segmented control. Two visual styles share one
    /// implementation:
    ///   • <b>Solid</b> — equal-width contiguous segments; the active one is
    ///     a solid yellow fill with dark text (mode switch: Spiral|Layer,
    ///     channel: Clay|Robot|Both).
    ///   • <b>Chips</b> — text-width boxes with gaps; the active one gets a
    ///     yellow border + soft accent fill (preset chips:
    ///     Porcelain|Stoneware|Earthenware).
    ///
    /// Replaces the stock <see cref="DropDown"/> / <see cref="CheckBox"/>
    /// used today for mode, channel, and preset selection. Raises
    /// <see cref="SelectionChanged"/> on a click that moves the selection.
    /// </summary>
    public class CciSegmented : Drawable
    {
        public enum SegStyle { Solid, Chips }

        private readonly List<string> _items;
        private readonly SegStyle _style;
        private int _selected;

        public event EventHandler<EventArgs> SelectionChanged;

        private const int SolidHeight = 28;
        private const int ChipHeight = 24;
        private const int ChipPadX = 12;
        private const int ChipGap = 8;
        private const int FontSize = 10;
        private const float Em = 0.06f;

        public CciSegmented(
            IEnumerable<string> items, SegStyle style = SegStyle.Solid,
            int selected = 0)
        {
            _items = new List<string>(items ?? new string[0]);
            _style = style;
            _selected = Clamp(selected);
            Height = style == SegStyle.Solid ? SolidHeight : ChipHeight;

            // Chips are intrinsically sized; give the layout a width to use.
            if (style == SegStyle.Chips)
            {
                var rects = ComputeRects();
                Width = rects.Length == 0 ? 0 : (int)Math.Ceiling(rects[rects.Length - 1].Right);
            }
        }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                int v = Clamp(value);
                if (v == _selected) return;
                _selected = v;
                Invalidate();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string SelectedText
        {
            get { return _items.Count == 0 ? null : _items[_selected]; }
        }

        /// <summary>Set the selection without raising
        /// <see cref="SelectionChanged"/> — for syncing the control to an
        /// external value (e.g. loaded settings) without re-firing handlers.</summary>
        public void SetSelectedQuiet(int index)
        {
            int v = Clamp(index);
            if (v == _selected) return;
            _selected = v;
            Invalidate();
        }

        private int Clamp(int i)
        {
            if (_items.Count == 0) return 0;
            if (i < 0) return 0;
            if (i >= _items.Count) return _items.Count - 1;
            return i;
        }

        private static Font Font() { return CciTheme.Sans(FontSize, CciTheme.CciWeight.Medium); }
        private static float Track() { return CciDraw.Tracking(FontSize, Em); }

        // Per-segment rectangles. Solid spans the control width equally;
        // chips are measured to their text. Used by both paint and hit-test
        // so they never disagree.
        private RectangleF[] ComputeRects()
        {
            var rects = new RectangleF[_items.Count];
            if (_items.Count == 0) return rects;

            if (_style == SegStyle.Solid)
            {
                float w = (float)Width / _items.Count;
                for (int i = 0; i < _items.Count; i++)
                    rects[i] = new RectangleF(i * w, 0, w, Height);
            }
            else
            {
                var font = Font();
                float tr = Track();
                float x = 0;
                for (int i = 0; i < _items.Count; i++)
                {
                    float tw = CciDraw.MeasureTracked(
                        font, _items[i].ToUpperInvariant(), tr).Width;
                    float cw = tw + ChipPadX * 2;
                    rects[i] = new RectangleF(x, 0, cw, Height);
                    x += cw + ChipGap;
                }
            }
            return rects;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Enabled && e.Buttons == MouseButtons.Primary)
            {
                var rects = ComputeRects();
                for (int i = 0; i < rects.Length; i++)
                {
                    if (rects[i].Contains(e.Location))
                    {
                        SelectedIndex = i;
                        break;
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.AntiAlias = true;
            bool en = Enabled;
            var font = Font();
            float tr = Track();
            var rects = ComputeRects();

            g.FillRectangle(CciTheme.Bg, new RectangleF(0, 0, Width, Height));

            if (_style == SegStyle.Solid)
            {
                for (int i = 0; i < rects.Length; i++)
                {
                    bool active = i == _selected;
                    Color fill = active
                        ? (en ? CciTheme.Accent : CciTheme.SurfaceAltSolid)
                        : CciTheme.InputBg;
                    g.FillRectangle(fill, rects[i]);

                    Color ink = active
                        ? (en ? CciTheme.OnAccent : CciTheme.Muted)
                        : CciTheme.Muted;
                    CciDraw.DrawTrackedCentered(
                        g, font, ink, rects[i], _items[i].ToUpperInvariant(), tr);
                }

                using (var pen = CciTheme.HairlinePen(CciTheme.Border))
                {
                    g.DrawRectangle(pen, 0.5f, 0.5f, Width - 1f, Height - 1f);
                    for (int i = 1; i < rects.Length; i++)
                        g.DrawLine(pen, rects[i].X, 0, rects[i].X, Height);
                }
            }
            else // Chips
            {
                for (int i = 0; i < rects.Length; i++)
                {
                    bool active = i == _selected;
                    var r = rects[i];

                    if (active)
                        g.FillRectangle(CciTheme.AccentSoft, r);

                    Color border = active
                        ? (en ? CciTheme.Accent : CciTheme.Border)
                        : CciTheme.Border;
                    using (var pen = CciTheme.HairlinePen(border))
                        g.DrawRectangle(pen, r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);

                    Color ink = active
                        ? (en ? CciTheme.Heading : CciTheme.Muted)
                        : CciTheme.Muted;
                    CciDraw.DrawTrackedCentered(
                        g, font, ink, r, _items[i].ToUpperInvariant(), tr);
                }
            }

            base.OnPaint(e);
        }
    }
}
