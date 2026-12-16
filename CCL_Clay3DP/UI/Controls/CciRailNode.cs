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
    /// The gutter element of the workflow rail: a small square node carrying
    /// a step number (01/02/03) and, when done, a check — plus a 1px vertical
    /// connector running down to the next node. Lives in the left column of
    /// the rail; the step's title/button/body sit in the right column at the
    /// same row height, so the connector visually links consecutive steps.
    ///
    /// States: Idle (hairline border, muted number) · Active (yellow border +
    /// number) · Done (green border + check) · Locked (dimmed).
    /// </summary>
    public class CciRailNode : Drawable
    {
        public enum NodeState { Idle, Active, Done, Locked }

        private string _number;
        private NodeState _state;
        private readonly bool _connectorBelow;

        public const int ColWidth = 28;
        private const int NodeSize = 24;

        public CciRailNode(
            string number, NodeState state = NodeState.Idle,
            bool connectorBelow = true)
        {
            _number = number ?? string.Empty;
            _state = state;
            _connectorBelow = connectorBelow;
            Width = ColWidth;
            Height = 48; // overridden by the rail layout to match the body row
        }

        public NodeState State
        {
            get { return _state; }
            set { if (_state != value) { _state = value; Invalidate(); } }
        }

        public string Number
        {
            get { return _number; }
            set { _number = value ?? string.Empty; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.AntiAlias = true;
            bool dim = _state == NodeState.Locked;

            g.FillRectangle(CciTheme.Bg, new RectangleF(0, 0, Width, Height));

            float nx = (ColWidth - NodeSize) / 2f;
            var node = new RectangleF(nx, 0, NodeSize, NodeSize);

            // Connector first, so the node box sits on top of it.
            if (_connectorBelow)
            {
                Color line = Fade(CciTheme.Border, dim);
                using (var pen = CciTheme.HairlinePen(line))
                    g.DrawLine(pen, ColWidth / 2f, node.Bottom, ColWidth / 2f, Height);
            }

            // Node fill + border by state.
            g.FillRectangle(CciTheme.SurfaceSolid, node);
            Color border;
            switch (_state)
            {
                case NodeState.Active: border = CciTheme.Accent; break;
                case NodeState.Done: border = CciTheme.Success; break;
                default: border = CciTheme.Border; break;
            }
            border = Fade(border, dim);
            using (var pen = CciTheme.HairlinePen(border))
                g.DrawRectangle(pen, node.X + 0.5f, node.Y + 0.5f, NodeSize - 1f, NodeSize - 1f);

            if (_state == NodeState.Done)
            {
                // Check glyph.
                using (var pen = new Pen(Fade(CciTheme.Success, dim), 2f))
                {
                    var p1 = new PointF(node.X + NodeSize * 0.26f, node.Y + NodeSize * 0.52f);
                    var p2 = new PointF(node.X + NodeSize * 0.44f, node.Y + NodeSize * 0.70f);
                    var p3 = new PointF(node.X + NodeSize * 0.74f, node.Y + NodeSize * 0.32f);
                    g.DrawLines(pen, new[] { p1, p2, p3 });
                }
            }
            else
            {
                Color num = _state == NodeState.Active ? CciTheme.Accent : CciTheme.Muted;
                var font = CciTheme.Mono(11);
                CciDraw.DrawTrackedCentered(g, font, Fade(num, dim), node, _number, 0);
            }

            base.OnPaint(e);
        }

        private static Color Fade(Color c, bool dim)
        {
            return dim ? new Color(c.R, c.G, c.B, c.A * 0.5f) : c;
        }
    }
}
