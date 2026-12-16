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
using System.Globalization;
using Eto.Drawing;
using Eto.Forms;

namespace CCL_Clay3DP.UI.Controls
{
    /// <summary>
    /// A numeric stepper styled to the CCI look: <c>[ – | value | + | unit ]</c>
    /// in a single hairline box, with a right-aligned mono value and a muted
    /// unit. The – / + hit zones fill yellow on hover. Replaces the stock
    /// <see cref="NumericStepper"/> in the Settings dialog (which can't be
    /// restyled). Clamps to min/max and raises <see cref="ValueChanged"/>.
    /// </summary>
    public class CciStepper : Drawable
    {
        private readonly double _min;
        private readonly double _max;
        private readonly double _step;
        private readonly int _decimals;
        private readonly string _unit;
        private double _value;

        public event EventHandler<EventArgs> ValueChanged;

        private const int BtnW = 24;
        private const int RowH = 28;
        private const int FontSize = 11;
        private const int ValuePadRight = 8;
        private const int UnitPadX = 6;

        private bool _hoverMinus;
        private bool _hoverPlus;

        public CciStepper(
            double min, double max, double step, int decimals,
            string unit = "", double value = 0)
        {
            _min = min;
            _max = max;
            _step = step;
            _decimals = decimals;
            _unit = unit ?? string.Empty;
            _value = Clamp(value);
            Height = RowH;
            Width = 132;
        }

        public double Value
        {
            get { return _value; }
            set { SetValue(value, raise: true); }
        }

        /// <summary>Set without raising <see cref="ValueChanged"/> — for
        /// initial load from settings.</summary>
        public void SetValueQuiet(double value) { SetValue(value, raise: false); }

        private void SetValue(double value, bool raise)
        {
            double v = Clamp(value);
            if (Math.Abs(v - _value) < 1e-9) return;
            _value = v;
            Invalidate();
            if (raise) ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        private double Clamp(double v)
        {
            if (v < _min) return _min;
            if (v > _max) return _max;
            return v;
        }

        private float UnitWidth()
        {
            if (_unit.Length == 0) return 0;
            var f = CciTheme.Mono(FontSize);
            return CciDraw.Measure(f, _unit).Width + UnitPadX * 2;
        }

        private RectangleF MinusRect() { return new RectangleF(0, 0, BtnW, Height); }
        private RectangleF PlusRect()
        {
            return new RectangleF(Width - UnitWidth() - BtnW, 0, BtnW, Height);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool m = MinusRect().Contains(e.Location);
            bool p = PlusRect().Contains(e.Location);
            if (m != _hoverMinus || p != _hoverPlus)
            {
                _hoverMinus = m;
                _hoverPlus = p;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            if (_hoverMinus || _hoverPlus)
            {
                _hoverMinus = _hoverPlus = false;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Enabled && e.Buttons == MouseButtons.Primary)
            {
                if (MinusRect().Contains(e.Location)) Value = _value - _step;
                else if (PlusRect().Contains(e.Location)) Value = _value + _step;
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.AntiAlias = true;
            bool en = Enabled;
            var full = new RectangleF(0, 0, Width, Height);
            float unitW = UnitWidth();

            g.FillRectangle(CciTheme.Bg, full);
            g.FillRectangle(CciTheme.InputBg, full);

            var minus = MinusRect();
            var plus = PlusRect();

            // Hover fills on the – / + zones.
            if (en && _hoverMinus) g.FillRectangle(CciTheme.Accent, minus);
            if (en && _hoverPlus) g.FillRectangle(CciTheme.Accent, plus);

            var symFont = CciTheme.Sans(14);
            Color minusInk = (en && _hoverMinus) ? CciTheme.OnAccent
                            : en ? CciTheme.Body : CciTheme.Muted;
            Color plusInk = (en && _hoverPlus) ? CciTheme.OnAccent
                            : en ? CciTheme.Body : CciTheme.Muted;
            CciDraw.DrawTrackedCentered(g, symFont, minusInk, minus, "–", 0);
            CciDraw.DrawTrackedCentered(g, symFont, plusInk, plus, "+", 0);

            // Value — mono, right-aligned in the gap between – and +.
            var valueFont = CciTheme.Mono(FontSize);
            string text = _value.ToString("F" + _decimals, CultureInfo.InvariantCulture);
            var ts = CciDraw.Measure(valueFont, text);
            var valueArea = new RectangleF(
                minus.Right, 0, plus.Left - minus.Right, Height);
            float vx = valueArea.Right - ValuePadRight - ts.Width;
            float vy = (Height - ts.Height) / 2f;
            g.DrawText(valueFont, en ? CciTheme.Heading : CciTheme.Muted, vx, vy, text);

            // Unit — muted mono at the far right.
            if (_unit.Length > 0)
            {
                var us = CciDraw.Measure(valueFont, _unit);
                float ux = Width - unitW + UnitPadX;
                float uy = (Height - us.Height) / 2f;
                g.DrawText(valueFont, CciTheme.Muted, ux, uy, _unit);
            }

            // Borders: outer box + the two internal dividers.
            using (var pen = CciTheme.HairlinePen(CciTheme.InputBorder))
            {
                g.DrawRectangle(pen, 0.5f, 0.5f, Width - 1f, Height - 1f);
                g.DrawLine(pen, minus.Right, 0, minus.Right, Height);
                g.DrawLine(pen, plus.Left, 0, plus.Left, Height);
                if (unitW > 0)
                    g.DrawLine(pen, Width - unitW, 0, Width - unitW, Height);
            }

            base.OnPaint(e);
        }
    }
}
