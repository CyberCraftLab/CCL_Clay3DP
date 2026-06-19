/* scene.jsx — Rhino 8 window chrome + isometric clay-print viewport.
   Exports to window: ClayScene, RhinoViewport */

const { Icon } = window.CCL;

// ---- isometric projection ---------------------------------------------------
const OX = 452, OY = 590;       // world origin on screen
const KX = 0.86 * 0.62, KY = 0.5 * 0.62;  // x/y diamond px per mm
const VS = 0.78;                // vertical px per mm
const RH = 0.62 * 0.92;         // ring radius px per mm (horizontal)

function P(x, y, z) {
  return [OX + (x - y) * KX, OY + (x + y) * KY - z * VS];
}

// vase silhouette radius at height fraction f (0..1)
function vaseR(f) {
  // foot -> belly -> neck -> rim
  const a = 26 + 40 * Math.sin(Math.min(1, f / 0.46) * Math.PI * 0.5);     // rise to belly
  const belly = 26 + 38 * Math.pow(Math.sin(Math.PI * Math.min(1, f * 0.92 + 0.04)), 1.1);
  let r = belly;
  if (f > 0.78) { // neck flare to rim
    const g = (f - 0.78) / 0.22;
    r = 30 + 14 * g - 6 * Math.sin(g * Math.PI);
  } else if (f > 0.5) {
    const g = (f - 0.5) / 0.28;
    r = 60 - 30 * g;            // belly -> neck
  } else {
    r = 26 + 34 * Math.sin((f / 0.5) * Math.PI * 0.5);
  }
  return Math.max(12, r);
}

function riskColor(t) { // 0 safe(green) .. 1 risk(red)
  if (t < 0.5) { const u = t / 0.5; return `rgb(${Math.round(74 + u * 181)},${Math.round(222 + u * 15)},${Math.round(128 - u * 128)})`; }
  const u = (t - 0.5) / 0.5; return `rgb(255,${Math.round(237 - u * 130)},${Math.round(0 + u * 107)})`;
}

function ClayScene({ cfg, mode, analyzed, busy }) {
  const preset = window.CCL.CLAY_PRESETS[cfg.preset] || window.CCL.CLAY_PRESETS.Stoneware;
  const H = 190;
  const N = Math.min(70, Math.max(24, Math.round(H / cfg.layerHeight)));
  const W = cfg.bvW, D = cfg.bvD;

  // build volume box corners
  const bv = [
    P(-W/2,-D/2,0), P(W/2,-D/2,0), P(W/2,D/2,0), P(-W/2,D/2,0),
  ];
  const bvTopZ = 1000;
  const bvTop = [
    P(-W/2,-D/2,bvTopZ), P(W/2,-D/2,bvTopZ), P(W/2,D/2,bvTopZ), P(-W/2,D/2,bvTopZ),
  ];

  // floor grid lines (every 50mm)
  const grid = [];
  for (let g = -W/2; g <= W/2 + 1; g += 50) {
    grid.push([P(g,-D/2,0), P(g,D/2,0)]);
  }
  for (let g = -D/2; g <= D/2 + 1; g += 50) {
    grid.push([P(-W/2,g,0), P(W/2,g,0)]);
  }

  // rings
  const rings = [];
  for (let i = 0; i < N; i++) {
    const f = i / (N - 1);
    const z = f * H;
    const r = vaseR(f);
    const [cx, cy] = P(0, 0, z);
    const rx = r * RH, ry = r * RH * 0.5;
    // overhang risk from radius slope (outward growth underside = risk)
    const f2 = Math.min(1, (i + 1) / (N - 1));
    const dr = (vaseR(f2) - r);
    const risk = Math.max(0, Math.min(1, dr / 3.2 + (f > 0.82 ? 0.35 : 0)));
    rings.push({ cx, cy, rx, ry, risk, f, visible: !busy || f < 0.62 });
  }

  // silhouette path (left edge up, right edge down)
  let lp = '', rp = '';
  for (let i = 0; i < N; i++) {
    const f = i / (N - 1), z = f * H, r = vaseR(f);
    const [cx, cy] = P(0, 0, z);
    const rx = r * RH;
    lp += `${i === 0 ? 'M' : 'L'} ${(cx - rx).toFixed(1)} ${cy.toFixed(1)} `;
    rp = `L ${(cx + rx).toFixed(1)} ${cy.toFixed(1)} ` + rp;
  }
  const silhouette = lp + rp + 'Z';

  // skirt ring on floor
  const skirtR = vaseR(0) + 15;
  const [sx, sy] = P(0, 0, 0);

  // axis gizmo
  const gz = 46;
  const axes = [
    { p: P(gz,0,0), c: '#ff5b5b', l: 'X' },
    { p: P(0,gz,0), c: '#5bff8e', l: 'Y' },
    { p: P(0,0,gz), c: '#5b8eff', l: 'Z' },
  ];
  const o = P(0,0,0);

  const ringStroke = analyzed ? null : (mode === 'spiral' ? preset.lit : preset.color);

  return (
    <svg viewBox="0 0 1000 720" style={{ position: 'absolute', inset: 0, width: '100%', height: '100%' }}>
      <defs>
        <linearGradient id="claySil" x1="0" y1="0" x2="1" y2="0">
          <stop offset="0" stopColor={preset.dark} />
          <stop offset="0.5" stopColor={preset.color} />
          <stop offset="1" stopColor={preset.lit} />
        </linearGradient>
        <linearGradient id="bvFade" x1="0" y1="1" x2="0" y2="0">
          <stop offset="0" stopColor="#37c6d4" stopOpacity="0.55" />
          <stop offset="1" stopColor="#37c6d4" stopOpacity="0" />
        </linearGradient>
      </defs>

      {/* floor grid */}
      <g stroke="#ffffff" strokeOpacity="0.07" strokeWidth="1">
        {grid.map((ln, i) => <line key={i} x1={ln[0][0]} y1={ln[0][1]} x2={ln[1][0]} y2={ln[1][1]} />)}
      </g>
      {/* build plate outline */}
      <polygon points={bv.map(p => p.join(',')).join(' ')} fill="#37c6d4" fillOpacity="0.04" stroke="#37c6d4" strokeOpacity="0.4" strokeWidth="1.4" />

      {/* build volume verticals (fading up) + top */}
      <g>
        {bv.map((p, i) => <line key={i} x1={p[0]} y1={p[1]} x2={bvTop[i][0]} y2={bvTop[i][1]} stroke="url(#bvFade)" strokeWidth="1.3" />)}
        <polygon points={bvTop.map(p => p.join(',')).join(' ')} fill="none" stroke="#37c6d4" strokeOpacity="0.12" strokeWidth="1.2" strokeDasharray="4 4" />
      </g>

      {/* axis gizmo */}
      <g strokeWidth="2.2">
        {axes.map((a, i) => (
          <g key={i}>
            <line x1={o[0]} y1={o[1]} x2={a.p[0]} y2={a.p[1]} stroke={a.c} />
            <circle cx={a.p[0]} cy={a.p[1]} r="2.6" fill={a.c} />
            <text x={a.p[0] + (a.l === 'X' ? 6 : a.l === 'Y' ? -10 : -3)} y={a.p[1] + (a.l === 'Z' ? -5 : 4)} fill={a.c} fontSize="11" fontFamily="var(--font-mono)">{a.l}</text>
          </g>
        ))}
      </g>

      {/* skirt */}
      <ellipse cx={sx} cy={sy} rx={skirtR * RH} ry={skirtR * RH * 0.5} fill="none" stroke="#5b8eff" strokeOpacity="0.7" strokeWidth="1.4" strokeDasharray="5 4" />

      {/* vessel solid */}
      <path d={silhouette} fill="url(#claySil)" fillOpacity={analyzed ? 0.32 : 0.9} stroke="none" />

      {/* layer rings */}
      <g fill="none" strokeWidth={mode === 'spiral' ? 1 : 1.3}>
        {rings.map((rg, i) => rg.visible && (
          <ellipse key={i} cx={rg.cx} cy={rg.cy} rx={rg.rx} ry={rg.ry}
            stroke={analyzed ? riskColor(rg.risk) : ringStroke}
            strokeOpacity={analyzed ? 0.95 : (mode === 'spiral' ? 0.5 : 0.8)}
            strokeDasharray={mode === 'spiral' ? '0' : '0'} />
        ))}
      </g>
      {/* rim opening */}
      {!busy && (() => { const f = 1, r = vaseR(1); const [cx, cy] = P(0,0,H); const rx = r * RH; return (
        <ellipse cx={cx} cy={cy} rx={rx} ry={rx * 0.5} fill="#000" fillOpacity="0.35" stroke={preset.dark} strokeWidth="1.2" />
      ); })()}

      {/* dimension label */}
      <text x={bvTop[1][0] + 8} y={bvTop[1][1] + 4} fill="#37c6d4" fillOpacity="0.6" fontSize="10" fontFamily="var(--font-mono)">{`${cfg.bvW}×${cfg.bvD}×${cfg.bvH}`}</text>
    </svg>
  );
}

// ---- Rhino window chrome ----------------------------------------------------
function RhinoViewport({ cfg, mode, analyzed, busy, dock, dockWidth = 360 }) {
  const tools = ['move', 'rotate', 'box', 'cylinder', 'grid', 'layers', 'ruler', 'target'];
  return (
    <div className="rhino-win">
      <div className="rhino-titlebar">
        <div style={{ display: 'flex', gap: 7 }}>
          <span className="rhino-dot" style={{ background: '#ff5f57' }} />
          <span className="rhino-dot" style={{ background: '#febc2e' }} />
          <span className="rhino-dot" style={{ background: '#28c840' }} />
        </div>
        <div className="rhino-title">Rhinoceros 8 — vessel_07.3dm</div>
      </div>
      <div className="rhino-menubar">
        {['File', 'Edit', 'View', 'Curve', 'Surface', 'Solid', 'Mesh', 'Tools', 'Analyze', 'Render', 'Help'].map(m => <span key={m}>{m}</span>)}
      </div>
      <div className="rhino-toolbar">
        {tools.map((t, i) => <span key={i} className="rhino-tool"><Icon name={t} size={13} /></span>)}
        <span style={{ flex: 1 }} />
        <span className="pl-mono" style={{ fontSize: 10, color: '#7d7d85' }}>CCL-ALTAR-01</span>
      </div>
      <div className="rhino-cmd">Command: <b>CCL_Clay3DP</b> <span style={{ color: '#5b8eff' }}>panel shown</span></div>
      <div className="rhino-body">
        <div className="rhino-viewport">
          <div className="rhino-vptab">
            <span>Top</span><span>Front</span><span>Right</span><span className="on">Perspective</span>
          </div>
          <ClayScene cfg={cfg} mode={mode} analyzed={analyzed} busy={busy} />
          <div className="vp-label" style={{ left: 12, bottom: 8 }}>Perspective · Rendered</div>
        </div>
        {dock && (
          <div className="rhino-dock" style={{ width: dockWidth }}>
            <div className="rhino-dock-tab">
              <img src="assets/cci-logo.png" alt="" />
              <span>Clay3DP</span>
            </div>
            <div style={{ flex: 1, minHeight: 0, overflow: 'hidden' }}>{dock}</div>
          </div>
        )}
      </div>
      <div className="rhino-statusbar">
        <span className="pl-mono">x 0.00  y 0.00  z 0.00</span>
        <span style={{ flex: 1 }} />
        <div className="rhino-osnap">
          {['End', 'Near', 'Point', 'Mid', 'Cen', 'Int', 'Perp'].map((o, i) => <span key={o} data-on={i < 3 ? 'true' : 'false'}>{o}</span>)}
        </div>
        <span style={{ flex: 1 }} />
        <span className="pl-mono">Grid Snap · Ortho · Planar</span>
      </div>
    </div>
  );
}

window.CCLScene = { ClayScene, RhinoViewport };
