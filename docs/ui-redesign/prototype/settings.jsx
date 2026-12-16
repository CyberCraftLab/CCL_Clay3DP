/* settings.jsx — redesigned CCL_Clay3DP settings dialog.
   Exports to window: SettingsDialog */

const { Icon: IconS, CLAY_PRESETS: PRESETS_S, fmt: fmtS } = window.CCL;
const DS_S = window.CyberCraftInstituteDesignSystem_eae3bd;

function NumField({ label, hint, val, set, min, max, step, dec = 1, unit, disabled }) {
  const clamp = (v) => Math.max(min, Math.min(max, v));
  return (
    <div className="set-field" style={{ opacity: disabled ? 0.45 : 1 }}>
      <div><label>{label}</label>{hint && <div className="hint">{hint}</div>}</div>
      <div className="set-num">
        <button disabled={disabled} onClick={() => set(clamp(+(val - step).toFixed(4)))}>–</button>
        <input value={fmtS(val, dec)} readOnly />
        <button disabled={disabled} onClick={() => set(clamp(+(val + step).toFixed(4)))}>+</button>
        {unit && <span className="unit">{unit}</span>}
      </div>
    </div>
  );
}

function ToggleField({ label, hint, val, set, disabled }) {
  return (
    <div className="set-field" style={{ opacity: disabled ? 0.45 : 1 }}>
      <div><label>{label}</label>{hint && <div className="hint">{hint}</div>}</div>
      <div className="pl-switch" data-on={!!val} onClick={() => !disabled && set(!val)}><i /></div>
    </div>
  );
}

function SegField({ label, hint, val, set, options }) {
  return (
    <div className="set-field">
      <div><label>{label}</label>{hint && <div className="hint">{hint}</div>}</div>
      <div className="pl-seg">
        {options.map(o => <button key={o} data-on={val === o} onClick={() => set(o)}>{o}</button>)}
      </div>
    </div>
  );
}

function Group({ icon, title, children }) {
  return (
    <div className="set-group">
      <h4><IconS name={icon} />{title}</h4>
      <div className="set-body">{children}</div>
    </div>
  );
}

function SettingsDialog({ cfg, mode, onApply, onClose, embedded }) {
  const [d, setD] = React.useState({ ...cfg, mode });
  const set = (k, v) => setD(s => ({ ...s, [k]: v }));
  const setPreset = (name) => {
    const pr = PRESETS_S[name];
    setD(s => ({ ...s, preset: name, ...(pr ? { /* keep custom edits but seed bead/overhang */ } : {}) }));
  };
  const applyPresetVals = (name) => {
    const pr = PRESETS_S[name];
    if (pr) setD(s => ({ ...s, preset: name }));
  };
  const isLayer = d.mode === 'layer';

  const cardStyle = embedded
    ? { width: '100%', height: '100%', display: 'flex', flexDirection: 'column', padding: 0, border: 'none', boxShadow: 'none' }
    : { width: 'min(94%, 920px)', maxHeight: '92%', display: 'flex', flexDirection: 'column', padding: 0 };
  const card = (
      <div className="cci-overlay pl-root" style={cardStyle} onClick={e => e.stopPropagation()}>
        {/* header */}
        <div style={{ display: 'flex', alignItems: 'center', gap: 12, padding: '14px 18px', borderBottom: '1px solid var(--color-border)' }}>
          <img src="assets/cci-logo.png" alt="CCI" style={{ width: 30, height: 30 }} />
          <div style={{ flex: 1 }}>
            <div style={{ fontSize: 15, fontWeight: 600, color: 'var(--color-heading)' }}>CyberCraft Lab · 3DP interface</div>
            <div className="pl-eyebrow" style={{ marginTop: 2 }}>Pipeline configuration</div>
          </div>
          <span className="badge badge-warning">Alpha 1.2</span>
          <button className="pl-iconbtn" onClick={onClose}><IconS name="x" /></button>
        </div>

        {/* body */}
        <div style={{ overflow: 'auto', padding: 16 }}>
          <div className="set-grid" style={{ gridTemplateColumns: '1fr 1fr' }}>
            <Group icon="droplet" title="Clay material">
              <div className="set-field">
                <label>Preset</label>
                <div className="pl-seg">
                  {Object.keys(PRESETS_S).map(k => <button key={k} data-on={d.preset === k} onClick={() => applyPresetVals(k)}>{k}</button>)}
                </div>
              </div>
              <NumField label="Bead diameter" hint="Drives infill spacing & analyzer" val={PRESETS_S[d.preset].bead} set={() => {}} min={0.5} max={20} step={0.5} dec={1} unit="mm" disabled />
              <NumField label="Max overhang" hint="Tilt the wet clay holds" val={PRESETS_S[d.preset].overhang} set={() => {}} min={1} max={60} step={1} dec={0} unit="deg" disabled />
              <NumField label="Material density" val={PRESETS_S[d.preset].density} set={() => {}} min={0.5} max={5} step={0.1} dec={2} unit="g/cm³" disabled />
              <NumField label="Water added" val={d.water ?? PRESETS_S[d.preset].water} set={v => set('water', v)} min={0} max={30} step={0.5} dec={1} unit="%" />
              <ToggleField label="Shrinkage compensation" hint="Scale up so fired size matches model" val={d.enableShrink} set={v => set('enableShrink', v)} />
              <NumField label="Total shrinkage" val={d.shrinkPct} set={v => set('shrinkPct', v)} min={0} max={25} step={0.5} dec={1} unit="%" disabled={!d.enableShrink} />
            </Group>

            <Group icon="scissors" title="Toolpath">
              <SegField label="Slice mode" val={d.mode === 'spiral' ? 'Spiral' : 'Layer'} set={v => set('mode', v === 'Spiral' ? 'spiral' : 'layer')} options={['Spiral', 'Layer']} />
              <NumField label="Layer height" hint="0.5–1.0× bead for clay" val={d.layerHeight} set={v => set('layerHeight', v)} min={0.1} max={50} step={0.5} dec={1} unit="mm" />
              <NumField label="Frame spacing" hint="Arc-length between robot frames" val={d.frameSpacing} set={v => set('frameSpacing', v)} min={0.1} max={50} step={0.5} dec={1} unit="mm" />
              <SegField label="Direction" val={d.directionCCW ? 'CCW' : 'CW'} set={v => set('directionCCW', v === 'CCW')} options={['CCW', 'CW']} />
              <ToggleField label="Outer wall bracing" hint="Layer mode · ruled geometry only" val={d.bracing} set={v => set('bracing', v)} disabled={!isLayer} />
              <NumField label="Bracing contact points" val={d.bracingPts} set={v => set('bracingPts', v)} min={4} max={500} step={1} dec={0} disabled={!isLayer || !d.bracing} />
              <ToggleField label="Sinusoidal bracing" hint="Smooth cosine vs. zigzag" val={d.sinusoidal} set={v => set('sinusoidal', v)} disabled={!isLayer || !d.bracing} />
              <ToggleField label="Base raft" hint="Multi-layer skirt + crosshatch infill" val={d.enableBase} set={v => set('enableBase', v)} />
              <NumField label="Base layer count" val={d.baseLayers} set={v => set('baseLayers', v)} min={2} max={10} step={1} dec={0} disabled={!d.enableBase} />
            </Group>

            <Group icon="bot" title="Robot / extruder">
              <NumField label="Feed rate" hint="Tool-tip print speed" val={d.feedRate} set={v => set('feedRate', v)} min={1} max={500} step={5} dec={0} unit="mm/s" />
              <NumField label="Travel speed" val={d.travelSpeed} set={v => set('travelSpeed', v)} min={1} max={500} step={5} dec={0} unit="mm/s" />
              <NumField label="Spindle (S value)" hint="Extruder driver · RPM = 0.386·S + 14.94" val={d.spindle} set={v => set('spindle', v)} min={0} max={9999} step={10} dec={0} />
              <SegField label="Nozzle tool" val={d.nozzle} set={v => set('nozzle', v)} options={['T10', 'T11', 'T12']} />
              <div className="set-field">
                <label>Project name</label>
                <input value={d.project} onChange={e => set('project', e.target.value)} style={{ width: 150, fontFamily: 'var(--font-mono)', fontSize: 12, padding: '5px 8px' }} />
              </div>
            </Group>

            <Group icon="box" title="Build volume">
              <NumField label="Width (X)" val={d.bvW} set={v => set('bvW', v)} min={1} max={5000} step={10} dec={0} unit="mm" />
              <NumField label="Depth (Y)" val={d.bvD} set={v => set('bvD', v)} min={1} max={5000} step={10} dec={0} unit="mm" />
              <NumField label="Height (Z)" val={d.bvH} set={v => set('bvH', v)} min={1} max={5000} step={10} dec={0} unit="mm" />
              <div className="cci-notice" style={{ fontSize: 11, marginTop: 4 }}>Centered on world origin · CCL-ALTAR-01 default 400 × 400 × 1000.</div>
            </Group>
          </div>
        </div>

        {/* footer */}
        <div style={{ display: 'flex', alignItems: 'center', gap: 8, padding: '12px 18px', borderTop: '1px solid var(--color-border)' }}>
          <button className="act" style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}><IconS name="upload" size={13} />Import…</button>
          <button className="act" style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}><IconS name="download" size={13} />Export…</button>
          <span style={{ flex: 1 }} />
          <button className="btn-ghost" onClick={onClose} style={{ padding: '0.5rem 1.2rem' }}>Cancel</button>
          <button className="btn" onClick={() => onApply(d)} style={{ padding: '0.5rem 1.2rem' }}>Save changes</button>
        </div>
      </div>
  );
  return embedded ? card : <div className="pl-scrim" onClick={onClose}>{card}</div>;
}

window.SettingsDialog = SettingsDialog;
