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

namespace CCL_Clay3DP.UI.Controls
{
    /// <summary>
    /// Small drawing helpers shared by the <c>Cci*</c> Drawable controls:
    /// offscreen text measurement and manual letter-spacing ("tracking").
    ///
    /// Eto has no native letter-spacing, but the CCI look leans on tracked
    /// uppercase for buttons / eyebrows / segments. We approximate it by
    /// drawing each glyph at a running x advanced by its own width plus a
    /// fixed tracking value (README: "hand-space in Drawable text if you
    /// want the exact look").
    /// </summary>
    internal static class CciDraw
    {
        /// <summary>
        /// Measure a string with the given font without a live paint
        /// context, by drawing onto a throwaway 1×1 bitmap.
        /// </summary>
        public static SizeF Measure(Font font, string text)
        {
            if (string.IsNullOrEmpty(text)) text = " ";
            using (var bmp = new Bitmap(new Size(1, 1), PixelFormat.Format32bppRgba))
            using (var g = new Graphics(bmp))
            {
                return g.MeasureString(font, text);
            }
        }

        /// <summary>Tracking in px for a given font size, from an em factor.</summary>
        public static float Tracking(float fontSize, float em)
        {
            return fontSize * em;
        }

        /// <summary>Total size of <paramref name="text"/> rendered with
        /// per-glyph tracking.</summary>
        public static SizeF MeasureTracked(Font font, string text, float tracking)
        {
            if (string.IsNullOrEmpty(text)) return new SizeF(0, Measure(font, "Ag").Height);
            float w = 0f, h = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                var s = CciDraw.Measure(font, text[i].ToString());
                w += s.Width;
                if (s.Height > h) h = s.Height;
                if (i < text.Length - 1) w += tracking;
            }
            return new SizeF(w, h);
        }

        /// <summary>Draw tracked text with its top-left at (x, y).</summary>
        public static void DrawTracked(
            Graphics g, Font font, Color color,
            float x, float y, string text, float tracking)
        {
            if (string.IsNullOrEmpty(text)) return;
            float cx = x;
            for (int i = 0; i < text.Length; i++)
            {
                string s = text[i].ToString();
                g.DrawText(font, color, cx, y, s);
                cx += CciDraw.Measure(font, s).Width + tracking;
            }
        }

        /// <summary>Draw tracked text centered within <paramref name="rect"/>.</summary>
        public static void DrawTrackedCentered(
            Graphics g, Font font, Color color,
            RectangleF rect, string text, float tracking)
        {
            var size = MeasureTracked(font, text, tracking);
            float x = rect.X + (rect.Width - size.Width) / 2f;
            float y = rect.Y + (rect.Height - size.Height) / 2f;
            DrawTracked(g, font, color, x, y, text, tracking);
        }
    }
}
