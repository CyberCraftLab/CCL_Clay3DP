/* shared.jsx — icons, clay data, defaults, workflow hook, context.
   Exports to window: ICONS, Icon, CLAY_PRESETS, DEFAULTS, usePipeline,
   PluginCtx, fmt. */

// ---- inline Lucide-style icons (2px stroke, 24 viewBox, currentColor) -------
const ICONS = {
  sliders: '<line x1="21" y1="4" x2="14" y2="4"/><line x1="10" y1="4" x2="3" y2="4"/><line x1="21" y1="12" x2="12" y2="12"/><line x1="8" y1="12" x2="3" y2="12"/><line x1="21" y1="20" x2="16" y2="20"/><line x1="12" y1="20" x2="3" y2="20"/><line x1="14" y1="2" x2="14" y2="6"/><line x1="8" y1="10" x2="8" y2="14"/><line x1="16" y1="18" x2="16" y2="22"/>',
  scissors: '<circle cx="6" cy="6" r="3"/><circle cx="6" cy="18" r="3"/><line x1="20" y1="4" x2="8.12" y2="15.88"/><line x1="14.47" y1="14.48" x2="20" y2="20"/><line x1="8.12" y1="8.12" x2="12" y2="12"/>',
  gauge: '<path d="m12 14 4-4"/><path d="M3.34 19a10 10 0 1 1 17.32 0"/>',
  send: '<path d="M14.536 21.686a.5.5 0 0 0 .937-.024l6.5-19a.496.496 0 0 0-.635-.635l-19 6.5a.5.5 0 0 0-.024.937l7.93 3.18a2 2 0 0 1 1.112 1.11z"/><path d="m21.854 2.147-10.94 10.939"/>',
  play: '<polygon points="6 3 20 12 6 21 6 3"/>',
  box: '<path d="M21 8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16Z"/><path d="m3.3 7 8.7 5 8.7-5"/><path d="M12 22V12"/>',
  cylinder: '<ellipse cx="12" cy="5" rx="9" ry="3"/><path d="M3 5v14a9 3 0 0 0 18 0V5"/>',
  layers: '<path d="m12.83 2.18a2 2 0 0 0-1.66 0L2.6 6.08a1 1 0 0 0 0 1.83l8.58 3.91a2 2 0 0 0 1.66 0l8.58-3.9a1 1 0 0 0 0-1.83Z"/><path d="m6.08 9.5-3.48 1.59a1 1 0 0 0 0 1.83l8.59 3.9a2 2 0 0 0 1.66 0l8.58-3.9a1 1 0 0 0 0-1.83L17.92 9.5"/>',
  alert: '<path d="m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3Z"/><line x1="12" y1="9" x2="12" y2="13"/><line x1="12" y1="17" x2="12.01" y2="17"/>',
  check: '<polyline points="20 6 9 17 4 12"/>',
  chevdown: '<polyline points="6 9 12 15 18 9"/>',
  chevright: '<polyline points="9 18 15 12 9 6"/>',
  x: '<line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/>',
  folder: '<path d="M6 14l1.5-2.9A2 2 0 0 1 9.24 10H20a2 2 0 0 1 1.94 2.5l-1.55 6a2 2 0 0 1-1.94 1.5H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h3.93a2 2 0 0 1 1.66.9l.82 1.2a2 2 0 0 0 1.66.9H18a2 2 0 0 1 2 2v2"/>',
  download: '<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="7 10 12 15 17 10"/><line x1="12" y1="15" x2="12" y2="3"/>',
  upload: '<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="17 8 12 3 7 8"/><line x1="12" y1="3" x2="12" y2="15"/>',
  target: '<circle cx="12" cy="12" r="10"/><circle cx="12" cy="12" r="6"/><circle cx="12" cy="12" r="2"/>',
  rotate: '<path d="M21 12a9 9 0 1 1-2.64-6.36"/><polyline points="21 3 21 9 15 9"/>',
  bot: '<path d="M12 8V4H8"/><rect width="16" height="12" x="4" y="8" rx="2"/><path d="M2 14h2"/><path d="M20 14h2"/><path d="M15 13v2"/><path d="M9 13v2"/>',
  droplet: '<path d="M12 22a7 7 0 0 0 7-7c0-2-1-3.9-3-5.5s-3.5-4-4-6.5c-.5 2.5-2 4.9-4 6.5C6 11.1 5 13 5 15a7 7 0 0 0 7 7z"/>',
  ruler: '<path d="M21.3 8.7 8.7 21.3a1 1 0 0 1-1.4 0l-4.6-4.6a1 1 0 0 1 0-1.4L15.3 2.7a1 1 0 0 1 1.4 0l4.6 4.6a1 1 0 0 1 0 1.4Z"/><path d="m7.5 10.5 2 2"/><path d="m10.5 7.5 2 2"/><path d="m13.5 4.5 2 2"/><path d="m4.5 13.5 2 2"/>',
  power: '<path d="M12 2v10"/><path d="M18.4 6.6a9 9 0 1 1-12.77.04"/>',
  cog: '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/>',
  grid: '<rect width="18" height="18" x="3" y="3" rx="2"/><path d="M3 9h18"/><path d="M3 15h18"/><path d="M9 3v18"/><path d="M15 3v18"/>',
  move: '<polyline points="5 9 2 12 5 15"/><polyline points="9 5 12 2 15 5"/><polyline points="15 19 12 22 9 19"/><polyline points="19 9 22 12 19 15"/><line x1="2" y1="12" x2="22" y2="12"/><line x1="12" y1="2" x2="12" y2="22"/>',
  zap: '<polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/>',
};

function Icon({ name, size = 16, style, className }) {
  const d = ICONS[name] || '';
  return React.createElement('svg', {
    width: size, height: size, viewBox: '0 0 24 24', fill: 'none',
    stroke: 'currentColor', strokeWidth: 2, strokeLinecap: 'round', strokeLinejoin: 'round',
    style, className, dangerouslySetInnerHTML: { __html: d },
  });
}

// ---- clay presets (representative values) ----------------------------------
const CLAY_PRESETS = {
  Porcelain:  { bead: 2.0, overhang: 30, density: 2.40, water: 7.0,  color: '#e9e3d8', dark: '#b9b0a0', lit: '#f6f1e8' },
  Stoneware:  { bead: 3.0, overhang: 35, density: 2.30, water: 9.0,  color: '#c8765a', dark: '#8f4d3a', lit: '#e0987c' },
  Earthenware:{ bead: 4.0, overhang: 42, density: 1.95, water: 11.5, color: '#a8503a', dark: '#702f20', lit: '#c66c50' },
};

const DEFAULTS = {
  preset: 'Stoneware',
  layerHeight: 2.0,
  frameSpacing: 5.0,
  directionCCW: true,
  bracingPts: 24,
  sinusoidal: false,
  enableBase: true,
  baseLayers: 3,
  enableShrink: true,
  shrinkPct: 12.0,
  feedRate: 40,
  travelSpeed: 80,
  spindle: 200,
  nozzle: 'T10',
  bvW: 400, bvD: 400, bvH: 1000,
  project: '3DP_Template',
};

function fmt(n, d = 0) {
  return Number(n).toLocaleString('en-US', { minimumFractionDigits: d, maximumFractionDigits: d });
}

// ---- shared workflow hook ---------------------------------------------------
// Drives one panel instance. `gw` (global workflow) seeds the locked/unlocked/
// busy state from the Tweaks panel; local interaction can advance past it.
function usePipeline(cfg, gw, mode) {
  const presetData = CLAY_PRESETS[cfg.preset] || CLAY_PRESETS.Stoneware;
  // derive frame/layer estimates from config so the readouts feel real
  const layers = Math.max(1, Math.round(180 / cfg.layerHeight));
  const frames = Math.round((layers * 880) / Math.max(1, cfg.frameSpacing) / 10);
  const skirtMm = 15;
  const issues = mode === 'layer' ? 2 : 3;
  const estMin = Math.round((frames * (60 / Math.max(1, cfg.feedRate))) / 18);

  const baseLocked  = gw === 'locked';
  const baseBusy    = gw === 'busy';

  const [sliced, setSliced]   = React.useState(gw === 'busy' ? false : (gw !== 'locked'));
  const [analyzed, setAnalyzed] = React.useState(false);
  const [sent, setSent]       = React.useState(false);
  const [busy, setBusy]       = React.useState(baseBusy);
  const [prog, setProg]       = React.useState(baseBusy ? 0.62 : 0);
  const [channel, setChannel] = React.useState('Clay');
  const [log, setLog]         = React.useState([]);
  const timer = React.useRef(null);

  // re-seed when the global workflow tweak changes
  React.useEffect(() => {
    if (timer.current) { clearInterval(timer.current); timer.current = null; }
    if (gw === 'locked') { setSliced(false); setAnalyzed(false); setSent(false); setBusy(false); setProg(0);
      setLog([{ t: 'Open Settings to begin', s: 'idle' }]); }
    else if (gw === 'busy') { setBusy(true); setProg(0.62); setSliced(false); setAnalyzed(false); setSent(false);
      setLog([{ t: 'translated 84.2mm to origin', s: 'ok' }, { t: 'slicing contours\u2026 62%', s: 'idle' }]); }
    else { setBusy(false); setProg(1); setSliced(true); setAnalyzed(false); setSent(false);
      setLog([{ t: 'translated 84.2mm to origin', s: 'ok' }, { t: 'spiral slice complete', s: 'ok' }]); }
    return () => { if (timer.current) clearInterval(timer.current); };
  }, [gw]);

  const pushLog = (t, s = 'idle') => setLog(l => [...l.slice(-6), { t, s }]);

  const runSlice = () => {
    if (baseLocked || busy) return;
    setBusy(true); setProg(0); setAnalyzed(false); setSent(false);
    pushLog('translated 84.2mm to origin', 'ok');
    let p = 0;
    timer.current = setInterval(() => {
      p += 0.08 + Math.random() * 0.06;
      if (p >= 1) {
        p = 1; clearInterval(timer.current); timer.current = null;
        setBusy(false); setSliced(true);
        pushLog(`${mode === 'layer' ? 'layer' : 'spiral'} slice complete \u00b7 ${fmt(frames)} frames`, 'ok');
      }
      setProg(p);
    }, 180);
  };
  const runAnalyze = () => {
    if (!sliced || busy) return;
    setAnalyzed(true);
    pushLog(`${channel} heatmap \u00b7 ${issues} risk zones flagged`, 'warn');
  };
  const runSend = () => {
    if (!sliced || busy) return;
    setSent(true);
    pushLog('sent to RoboDK \u00b7 3DP_Template regenerated', 'ok');
  };
  const runAll = () => { runSlice(); };
  const reset = () => {
    if (timer.current) clearInterval(timer.current);
    setSliced(false); setAnalyzed(false); setSent(false); setBusy(false); setProg(0);
  };

  return {
    presetData, layers, frames, skirtMm, issues, estMin,
    sliced, analyzed, sent, busy, prog, channel, setChannel, log,
    locked: baseLocked, runSlice, runAnalyze, runSend, runAll, reset,
  };
}

window.CCL = { ICONS, Icon, CLAY_PRESETS, DEFAULTS, fmt, usePipeline };
