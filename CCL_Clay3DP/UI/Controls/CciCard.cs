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
    /// A frosted-surface card with a 1px hairline border that hosts ordinary
    /// Eto controls (labels, rows, other Cci controls). The border is drawn
    /// with the reliable "1px padding on a border-colored panel wrapping a
    /// surface-colored inner panel" idiom rather than custom paint, so it
    /// renders crisply on every Eto backend and keeps square corners.
    ///
    /// For cards that are themselves a single clickable, fully-painted unit
    /// (e.g. the material summary card with swatch + chevron) a dedicated
    /// Drawable is the better fit — this type is the generic container used
    /// for the Settings groups and mini-stat groupings.
    /// </summary>
    public class CciCard : Panel
    {
        private readonly Panel _inner;

        /// <param name="alt">Use the brighter <c>surface-alt</c> fill
        /// (stat tiles / hover surfaces) instead of the base surface.</param>
        public CciCard(bool alt = false)
        {
            Padding = new Padding((int)CciTheme.HairlineWidth);
            BackgroundColor = CciTheme.BorderSolid;

            _inner = new Panel
            {
                BackgroundColor = alt ? CciTheme.SurfaceAltSolid : CciTheme.SurfaceSolid,
                Padding = new Padding(CciTheme.Space3),
            };
            base.Content = _inner;
        }

        /// <summary>Inner content padding (defaults to 12px on all sides).</summary>
        public int InnerPadding
        {
            set { _inner.Padding = new Padding(value); }
        }

        /// <summary>The hosted content. Shadows <see cref="Panel.Content"/>
        /// so callers set the inner (surface) panel's child, not the outer
        /// border panel's.</summary>
        public new Control Content
        {
            get { return _inner.Content; }
            set { _inner.Content = value; }
        }
    }
}
