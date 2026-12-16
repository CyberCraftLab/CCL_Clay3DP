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

        /// <summary>Window / panel background. The handoff token is
        /// <c>#0E0E10</c> (near-black); lifted to <c>#2D2D33</c> here because
        /// the pure value read as too dark on the lab monitor. A mid-charcoal
        /// field — tune this single value to taste.</summary>
        public static readonly Color Bg = Color.FromArgb(0x2D, 0x2D, 0x33);

        /// <summary>Dialog / popover surface (solid stand-in for the
        /// web design's frosted glass — Eto has no backdrop blur). Sits a
        /// step above <see cref="Bg"/>.</summary>
        public static readonly Color OverlayBg = Color.FromArgb(0x35, 0x35, 0x3B);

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

        // ---- Opaque composites ----------------------------------------
        //
        // The surface/border/input tokens above are translucent so they can
        // be painted over an arbitrary background in custom Drawable paint.
        // But Eto <c>Panel.BackgroundColor</c> wants an OPAQUE color (the
        // border-via-1px-padding card idiom paints solid fills, and
        // translucent panel backgrounds render inconsistently across
        // backends). These are the same tokens pre-flattened onto
        // <see cref="Bg"/> so a Panel reads identically to a painted surface.

        /// <summary>Flatten a (possibly translucent) color onto an opaque one.</summary>
        public static Color Composite(Color over, Color onto)
        {
            float a = over.A;
            return new Color(
                over.R * a + onto.R * (1f - a),
                over.G * a + onto.G * (1f - a),
                over.B * a + onto.B * (1f - a),
                1f);
        }

        public static readonly Color BorderSolid = Composite(Border, Bg);
        public static readonly Color SurfaceSolid = Composite(Surface, Bg);
        public static readonly Color SurfaceAltSolid = Composite(SurfaceAlt, Bg);
        public static readonly Color InputBgSolid = Composite(InputBg, Bg);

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

        /// <summary>
        /// Weight intent. Eto's basic <see cref="Font"/> only knows
        /// Regular and Bold, and its Bold maps to ~700 — too heavy for the
        /// CCI look, which wants 500–600 on labels/buttons and 600 on
        /// headings. Medium / Semibold are resolved by picking a matching
        /// named typeface from the family when one exists (e.g. "Segoe UI
        /// Semibold", "Outfit Medium"); when none exists they fall back to
        /// Regular — never to the heavy 700 — so text reads light, not bold.
        /// </summary>
        public enum CciWeight { Regular, Medium, Semibold, Bold }

        /// <summary>Brand sans (Outfit → Segoe UI → generic sans).</summary>
        public static Font Sans(float size, CciWeight weight = CciWeight.Regular)
        {
            return Resolve("S", SansCandidates, FontFamilies.Sans, size, weight);
        }

        /// <summary>Brand mono (IBM Plex Mono → Consolas → generic mono) —
        /// used for all numbers, IDs, statuses, dimensions, log lines.</summary>
        public static Font Mono(float size, CciWeight weight = CciWeight.Regular)
        {
            return Resolve("M", MonoCandidates, FontFamilies.Monospace, size, weight);
        }

        private static Font Resolve(
            string tier, string[] candidates, FontFamily generic,
            float size, CciWeight weight)
        {
            string key = tier + "|" + size.ToString("0.0") + "|" + (int)weight;
            if (_fontCache.TryGetValue(key, out var cached))
                return cached;

            Font font = null;
            foreach (var family in candidates)
            {
                font = TryFamily(family, size, weight);
                if (font != null) break;
            }
            if (font == null)
            {
                // Last resort: Eto's generic family always resolves.
                font = weight == CciWeight.Bold
                    ? new Font(generic, size, FontStyle.Bold)
                    : new Font(generic, size);
            }

            _fontCache[key] = font;
            return font;
        }

        // Build a font for one family at the requested weight, or null when
        // the family isn't usable on this machine (so Resolve tries the next
        // candidate). Medium/Semibold look for a named typeface and quietly
        // degrade to Regular rather than jumping to heavy Bold.
        private static Font TryFamily(string familyName, float size, CciWeight weight)
        {
            try
            {
                var family = new FontFamily(familyName);

                if (weight == CciWeight.Medium || weight == CciWeight.Semibold)
                {
                    string[] wants = weight == CciWeight.Medium
                        ? new[] { "medium" }
                        : new[] { "semibold", "semi bold", "demibold" };

                    bool any = false;
                    foreach (var tf in family.Typefaces)
                    {
                        any = true;
                        string n = (tf.Name ?? string.Empty).ToLowerInvariant();
                        foreach (var w in wants)
                            if (n.IndexOf(w, StringComparison.Ordinal) >= 0)
                                return new Font(tf, size);
                    }
                    if (!any) return null;        // family not really present
                    return new Font(family, size); // present, no semibold → Regular
                }

                // Probe the family resolves to at least one typeface.
                bool resolved = false;
                foreach (var tf in family.Typefaces) { resolved = true; break; }
                if (!resolved) return null;

                return weight == CciWeight.Bold
                    ? new Font(family, size, FontStyle.Bold)
                    : new Font(family, size);
            }
            catch
            {
                return null;
            }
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
