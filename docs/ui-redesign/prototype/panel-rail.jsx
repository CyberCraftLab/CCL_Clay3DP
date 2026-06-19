/* panel-rail.jsx — Direction A: vertical "Workflow Rail" plugin panel.
   Exports to window: PanelRail */

const { Icon, CLAY_PRESETS, fmt } = window.CCL;
const DS_A = window.CyberCraftInstituteDesignSystem_eae3bd;

function RailStep({ n, title, icon, state, sub, children }) {
  return (
    <div className="rail-step" data-state={state}>
      <div className="rail-gutter">
        <div className="rail-node">{state === 'done' ? <Icon name="check" size={15} /> : n}</div>
        {n !== '03' && <div className="rail-line" />}
      </div>
      <div className="rail-body">
        <div className="rail-title"><Icon name={icon} size={14} style={{ color: 'var(--color-text-muted)' }} />{title}</div>
        {sub && <div className="rail-sub">{sub}</div>}
        <div style={{ marginTop: 8, display: 'flex', flexDirection: 'column', gap: 7 }}>{children}</div>
      </div>
    </div>
  );
}

function PanelRail({ pipe, cfg, mode, setMode, setPreset, onOpenSettings, accent }) {
  const p = pipe;
  const preset = CLAY_PRESETS[cfg.preset];
  const locked = p.locked;

  const stepState = (done, active) => locked ? 'locked' : (done ? 'done' : (active ? 'active' : 'idle'));

  return (
    <div className="pl-root" style={{ display: 'flex', flexDirection: 'column', height: '100%', padding: 'var(--pad-card)', gap: 'var(--gap-card)', background: 'var(--cci-gradient)' }}>
      {/* header */}
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
        <div className="pl-lockup">
          <img src="assets/cci-logo.png" alt="CCI" />
          <div>
            <div className="pl-word">Clay<b>3DP</b></div>
          </div>
        </div>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
          <span className="badge badge-warning" style={{ fontSize: 9 }}>Alpha 1.2</span>
          <button className="pl-iconbtn" onClick={onOpenSettings} title="Settings"><Icon name="sliders" /></button>
        </div>
      </div>

      {/* material summary */}
      <button onClick={onOpenSettings} className="cci-card cci-card-interactive" style={{ padding: 'var(--pad-card)', textAlign: 'left', cursor: 'pointer', display: 'block', width: '100%' }}>
        <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
          <span className="pl-eyebrow">Clay material</span>
          <Icon name="chevright" size={13} style={{ color: 'var(--color-text-muted)' }} />
        </div>
        <div style={{ display: 'flex', alignItems: 'baseline', gap: 8, marginTop: 6 }}>
          <span style={{ width: 12, height: 12, background: preset.color, border: '1px solid rgba(255,255,255,0.25)' }} />
          <span style={{ fontSize: 15, fontWeight: 600, color: 'var(--color-heading)' }}>{cfg.preset}</span>
        </div>
        <div className="pl-mono" style={{ fontSize: 11, color: 'var(--color-text-muted)', marginTop: 6, display: 'flex', gap: 12 }}>
          <span>⌀{fmt(preset.bead, 1)}mm</span>
          <span>{preset.overhang}° max</span>
          <span>{cfg.enableShrink ? `+${fmt(cfg.shrinkPct, 0)}% shrink` : 'no shrink'}</span>
        </div>
      </button>

      {/* preset chips + mode */}
      <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
        {Object.keys(CLAY_PRESETS).map(k => (
          <button key={k} className="pl-chip" data-on={cfg.preset === k} onClick={() => setPreset(k)}>{k}</button>
        ))}
      </div>
      <div className="pl-seg" style={{ alignSelf: 'stretch' }}>
        <button data-on={mode === 'spiral'} onClick={() => setMode('spiral')} style={{ flex: 1 }}>Spiral slice</button>
        <button data-on={mode === 'layer'} onClick={() => setMode('layer')} style={{ flex: 1 }}>Layer slice</button>
      </div>

      {/* workflow rail */}
      <div style={{ flex: 1, minHeight: 0, paddingTop: 4 }}>
        <RailStep n="01" title="Slice" icon="scissors" state={stepState(p.sliced, !p.sliced && !locked)}
          sub={`${mode === 'spiral' ? 'Vase spiral' : 'Planar layers'} · ${fmt(cfg.layerHeight, 1)}mm layer · ${cfg.directionCCW ? 'CCW' : 'CW'}`}>
          {p.busy ? (
            <div>
              <div className="pl-prog"><i style={{ width: `${Math.round(p.prog * 100)}%` }} /></div>
              <div className="pl-mono" style={{ fontSize: 11, color: 'var(--cci-yellow)', marginTop: 6 }}>Slicing contours… {Math.round(p.prog * 100)}%</div>
            </div>
          ) : p.sliced ? (
            <div className="cci-card" style={{ padding: 8, display: 'flex', gap: 14 }}>
              <div><div className="pl-mono" style={{ fontSize: 15, color: 'var(--color-success)' }}>{fmt(p.frames)}</div><div className="pl-eyebrow">frames</div></div>
              <div><div className="pl-mono" style={{ fontSize: 15, color: 'var(--color-heading)' }}>{p.layers}</div><div className="pl-eyebrow">layers</div></div>
              <div><div className="pl-mono" style={{ fontSize: 15, color: 'var(--color-heading)' }}>{p.skirtMm}mm</div><div className="pl-eyebrow">skirt</div></div>
            </div>
          ) : (
            <button className="pl-block" disabled={locked} onClick={p.runSlice}><Icon name="scissors" />Pick geometry & slice</button>
          )}
        </RailStep>

        <RailStep n="02" title="Analyze" icon="gauge" state={stepState(p.analyzed, p.sliced && !p.analyzed)}
          sub="Printability heatmap on the mesh">
          <div className="pl-seg">
            {['Clay', 'Robot', 'Both'].map(c => (
              <button key={c} data-on={p.channel === c} onClick={() => p.setChannel(c)} style={{ flex: 1 }}>{c}</button>
            ))}
          </div>
          {p.analyzed ? (
            <div>
              <div className="pl-legend" />
              <div style={{ display: 'flex', justifyContent: 'space-between', marginTop: 5 }}>
                <span className="pl-eyebrow" style={{ color: 'var(--color-success)' }}>Safe</span>
                <span className="badge badge-warning">{p.issues} risk zones</span>
                <span className="pl-eyebrow" style={{ color: 'var(--color-danger)' }}>Sag risk</span>
              </div>
            </div>
          ) : (
            <button className="pl-block ghost" disabled={!p.sliced} onClick={p.runAnalyze}><Icon name="gauge" />Analyze printability</button>
          )}
        </RailStep>

        <RailStep n="03" title="Send to RoboDK" icon="send" state={stepState(p.sent, p.sliced && !p.sent)}
          sub={`Nozzle ${cfg.nozzle} · ${cfg.feedRate}mm/s · S${cfg.spindle}`}>
          {p.sent ? (
            <div className="cci-notice" style={{ fontSize: 11, display: 'flex', alignItems: 'center', gap: 8 }}>
              <Icon name="check" size={14} style={{ color: 'var(--color-success)' }} />3DP_Template regenerated — review in RoboDK before running.
            </div>
          ) : (
            <button className="pl-block" disabled={!p.sliced} onClick={p.runSend}><Icon name="send" />Send to RoboDK</button>
          )}
        </RailStep>
      </div>

      {/* secondary actions */}
      <div style={{ display: 'flex', gap: 8 }}>
        <button className="pl-block ghost" disabled={locked} onClick={p.runAll} style={{ flex: 1 }}><Icon name="zap" />Run all</button>
        <button className="pl-block ghost" disabled={!p.sliced} style={{ flex: 1 }}><Icon name="box" />Preview clay</button>
      </div>

      {/* console */}
      <div className="pl-console">
        {(p.log.length ? p.log : [{ t: 'ready', s: 'idle' }]).slice(-4).map((l, i) => (
          <div key={i} className={'pl-logline' + (l.s === 'warn' ? ' warn' : '')}>
            <span className="pl-caret">› </span>{l.s === 'ok' || l.s === 'warn' ? <b>{l.t}</b> : l.t}
          </div>
        ))}
      </div>
    </div>
  );
}

window.PanelRail = PanelRail;
