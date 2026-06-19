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

namespace CCL_Clay3DP.UI
{
    /// <summary>
    /// Single source of truth for the CyberCraft Institute (CCI) visual
    /// language used by the redesigned panel and Settings dialog: colors,
    /// fonts (with graceful fallbacks), spacing/metrics, and a couple of
    /// shared drawing helpers.
    ///
    /// Every value here comes from the design handoff at
    /// <c>docs/ui-redesign/README.md</c> ("Design tokens"). The custom
    /// <c>Cci*</c> Drawable controls read their colors/fonts/metrics from
    /// here so the look stays consistent and is tunable in one place.
    ///
    /// Eto note on color order: <see cref="Color.FromArgb(int,int,int,int)"/>
    /// takes (red, green, blue, alpha) — NOT the packed ARGB that
    /// System.Drawing uses. The <c>new Color(float,float,float,float)</c>
    /// constructor takes normalized 0..1 RGBA, which is how the
    /// translucent hairline/surface tokens are expressed.
    /// </summary>
    public static class CciTheme
    {
        // ---- Colors (see README → Design tokens → Colors) --------------

        /// <summary>Window / panel background.</summary>
        public static readonly Color Bg = Color.FromArgb(0x0E, 0x0E, 0x10);

        /// <summary>Dialog / popover surface (solid stand-in for the
        /// web design's frosted glass — Eto has no backdrop blur).</summary>
        public static readonly Color OverlayBg = Color.FromArgb(0x14, 0x14, 0x16);

        /// <summary>Headings, values, primary-button text fill.</summary>
        public static readonly Color Heading = Color.FromArgb(0xF4, 0xF4, 0xF6);

        /// <summary>Body text.</summary>
        public static readonly Color Body = Color.FromArgb(0xC7, 0xC7, 0xCD);

        /// <summary>Secondary / meta text, eyebrows.</summary>
        public static readonly Color Muted = Color.FromArgb(0xA4, 0xA4, 0xAC);

        /// <summary>The one brand accent. Used sparingly: button underbar,
        /// active segment/tab/rail node, highlights.</summary>
        public static readonly Color Accent = Color.FromArgb(0xFF, 0xED, 0x00);

        /// <summary>Tinted accent fill for active segments / chips.</summary>
        public static readonly Color AccentSoft = new Color(1f, 0.929f, 0f, 0.14f);

        /// <summary>Dark ink for text on the yellow accent / on the light
        /// primary button.</summary>
        public static readonly Color OnAccent = Color.FromArgb(0x11, 0x11, 0x14);

        /// <summary>Primary (light ink) button fill.</summary>
        public static readonly Color Primary = Heading;

        /// <summary>Status only — done / safe. Never a second brand color.</summary>
        public static readonly Color Success = Color.FromArgb(0x4A, 0xDE, 0x80);

        /// <summary>Status only — errors / sag risk. Never a second brand color.</summary>
        public static readonly Color Danger = Color.FromArgb(0xFF, 0x6B, 0x6B);

        /// <summary>Hairline border on every card / control. The workhorse
        /// separator.</summary>
        public static readonly Color Border = new Color(1f, 1f, 1f, 0.16f);

        /// <summary>Card / panel fill.</summary>
        public static readonly Color Surface = new Color(1f, 1f, 1f, 0.04f);

        /// <summary>Stat tiles, hover surface.</summary>
        public static readonly Color SurfaceAlt = new Color(1f, 1f, 1f, 0.07f);

        /// <summary>Text-field / stepper fill.</summary>
        public static readonly Color InputBg = new Color(1f, 1f, 1f, 0.06f);

        /// <summary>Brighter border used by inputs (vs. cards).</summary>
        public static readonly Color InputBorder = new Color(1f, 1f, 1f, 0.28f);

        /// <summary>Dark inset for the status console block.</summary>
        public static readonly Color ConsoleBg = new Color(0f, 0f, 0f, 0.32f);

        // ---- Metrics (see README → Spacing, radius, elevation) ---------

        /// <summary>Spacing scale, px. Index intent: 4·8·12·16·24·32·48.</summary>
        public const int Space1 = 4;
        public const int Space2 = 8;
        public const int Space3 = 12;
        public const int Space4 = 16;
        public const int Space5 = 24;
        public const int Space6 = 32;
        public const int Space7 = 48;

        /// <summary>Panel padding at regular density.</summary>
        public const int PanelPadding = 14;

        /// <summary>Gap between stacked sections.</summary>
        public const int SectionGap = 12;

        /// <summary>Square corners everywhere. Only the circular logo is round.</summary>
        public const int Radius = 0;

        /// <summary>Hairline border width, px.</summary>
        public const float HairlineWidth = 1f;

        /// <summary>Accent underbar thickness on the primary button.</summary>
        public const int Underbar = 3;

        // ---- Type scale (px) (see README → Typography) -----------------

        public const int FontXs = 12;   // meta, eyebrow body
        public const int FontSm = 14;   // body
        public const int FontBase = 16; // wordmark, headings
        public const int FontLg = 18;
        public const int FontXl = 22;   // big values

        /// <summary>Compact-panel body sits a touch smaller than the web base.</summary>
        public const int FontPanelBody = 12;

        /// <summary>Eyebrow / uppercase label size.</summary>
        public const int FontEyebrow = 11;

        // ---- Fonts -----------------------------------------------------
        //
        // Brand fonts are Outfit (sans) and IBM Plex Mono. They may not be
        // installed on a user's machine, so we try the brand family first
        // then fall back to a reliable system family. (A later polish slice
        // can embed the .ttf/.woff2 and register them so the brand names
        // resolve everywhere.) Constructed fonts are cached because the
        // Drawable controls repaint frequently.

        private static readonly string[] SansCandidates =
            { "Outfit", "Segoe UI" };

        private static readonly string[] MonoCandidates =
            { "IBM Plex Mono", "Consolas" };

        private static readonly Dictionary<string, Font> _fontCache =
            new Dictionary<string, Font>();

        /// <summary>Brand sans (Outfit → Segoe UI → generic sans).</summary>
        public static Font Sans(float size, bool bold = false)
        {
            return Resolve("S", SansCandidates, FontFamilies.Sans, size, bold);
        }

        /// <summary>Brand mono (IBM Plex Mono → Consolas → generic mono) —
        /// used for all numbers, IDs, statuses, dimensions, log lines.</summary>
        public static Font Mono(float size, bool bold = false)
        {
            return Resolve("M", MonoCandidates, FontFamilies.Monospace, size, bold);
        }

        private static Font Resolve(
            string tier, string[] candidates, FontFamily generic,
            float size, bool bold)
        {
            var style = bold ? FontStyle.Bold : FontStyle.None;
            string key = tier + "|" + size.ToString("0.0") + "|" + (bold ? "b" : "n");
            if (_fontCache.TryGetValue(key, out var cached))
                return cached;

            Font font = null;
            foreach (var family in candidates)
            {
                try
                {
                    font = new Font(family, size, style);
                    break;
                }
                catch
                {
                    // Family not installed on this machine — try the next.
                }
            }
            if (font == null)
            {
                // Last resort: Eto's generic family always resolves.
                font = new Font(generic, size, style);
            }

            _fontCache[key] = font;
            return font;
        }

        // ---- Drawing helpers -------------------------------------------

        /// <summary>A fresh 1px hairline pen in the given color. Callers
        /// dispose via <c>using</c> inside their Paint handler.</summary>
        public static Pen HairlinePen(Color color)
        {
            return new Pen(color, HairlineWidth);
        }

        /// <summary>The default hairline pen color (card/control border).</summary>
        public static Pen HairlinePen()
        {
            return new Pen(Border, HairlineWidth);
        }
    }
}
