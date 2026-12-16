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
    /// A small terminal-style status log: a dark inset block of monospace
    /// lines, each prefixed with a yellow <c>›</c>. Replaces the panel's two
    /// status labels — <c>SetStatus</c>/<c>SetDetail</c> feed lines in here.
    /// Shows the most recent lines that fit; older ones scroll off the top.
    /// </summary>
    public class CciConsole : Drawable
    {
        public enum LineKind { Normal, Active, Success, Warn }

        private struct Line
        {
            public string Text;
            public LineKind Kind;
        }

        private readonly List<Line> _lines = new List<Line>();
        private const int MaxStore = 200;

        private const int FontSize = 11;
        private const int Pad = 8;
        private const string Chevron = "›"; // ›

        private readonly float _lineStep;

        public CciConsole(int visibleLines = 4)
        {
            var f = CciTheme.Mono(FontSize);
            float lh = CciDraw.Measure(f, "Ag").Height;
            _lineStep = (float)Math.Ceiling(lh) + 3f;
            Height = (int)Math.Ceiling(_lineStep * visibleLines) + Pad * 2;
        }

        public void AddLine(string text, LineKind kind = LineKind.Normal)
        {
            _lines.Add(new Line { Text = text ?? string.Empty, Kind = kind });
            if (_lines.Count > MaxStore)
                _lines.RemoveRange(0, _lines.Count - MaxStore);
            Invalidate();
        }

        public void Clear()
        {
            _lines.Clear();
            Invalidate();
        }

        private static Color KindColor(LineKind kind)
        {
            switch (kind)
            {
                case LineKind.Active:
                case LineKind.Success: return CciTheme.Success;
                case LineKind.Warn: return CciTheme.Accent;
                default: return CciTheme.Body;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.AntiAlias = true;
            var full = new RectangleF(0, 0, Width, Height);

            g.FillRectangle(CciTheme.Bg, full);
            g.FillRectangle(CciTheme.ConsoleBg, full);
            using (var pen = CciTheme.HairlinePen(CciTheme.Border))
                g.DrawRectangle(pen, 0.5f, 0.5f, Width - 1f, Height - 1f);

            var font = CciTheme.Mono(FontSize);
            float chevW = CciDraw.Measure(font, Chevron).Width;

            int visible = Math.Max(1, (int)((Height - Pad * 2) / _lineStep));
            int start = Math.Max(0, _lines.Count - visible);

            float y = Pad;
            for (int i = start; i < _lines.Count; i++)
            {
                g.DrawText(font, CciTheme.Accent, Pad, y, Chevron);
                g.DrawText(font, KindColor(_lines[i].Kind),
                           Pad + chevW + 4f, y, _lines[i].Text);
                y += _lineStep;
            }

            base.OnPaint(e);
        }
    }
}
