/* panel-console.jsx — Direction B: "Mission Control" dashboard panel.
   Exports to window: PanelConsole */

const { Icon: IconC, CLAY_PRESETS: PRESETS_C, fmt: fmtC } = window.CCL;
const DS_B = window.CyberCraftInstituteDesignSystem_eae3bd;

function MCStat({ v, k, tone }) {
  return <div className="mc-stat"><div className={'v' + (tone ? ' ' + tone : '')}>{v}</div><div className="k">{k}</div></div>;
}

function PanelConsole({ pipe, cfg, mode, setMode, setPreset, onOpenSettings, accent }) {
  const p = pipe;
  const { Tabs } = DS_B;
  const preset = PRESETS_C[cfg.preset];
  const locked = p.locked;
  const fits = cfg.bvW >= 200 && cfg.bvH >= 200;

  const pstate = (done, active) => locked ? 'locked' : (done ? 'done' : (active ? 'active' : 'idle'));

  return (
    <div className="pl-root" style={{ display: 'flex', flexDirection: 'column', height: '100%', padding: 'var(--pad-card)', gap: 'var(--gap-card)', background: 'var(--cci-gradient)' }}>
      {/* header + toolbar */}
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
        <div className="pl-lockup">
          <img src="assets/cci-logo.png" alt="CCI" />
          <div className="pl-word">Clay<b>3DP</b></div>
          <span className="badge badge-warning" style={{ fontSize: 9, marginLeft: 4 }}>Alpha 1.2</span>
        </div>
        <span className="pl-mono pl-eyebrow">CCL-ALTAR-01</span>
      </div>
      <div style={{ display: 'flex', gap: 6 }}>
        <button className="act" onClick={onOpenSettings} style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}><IconC name="sliders" size={13} />Settings</button>
        <button className="act act-solid" disabled={locked} onClick={p.runAll} style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}><IconC name="zap" size={13} />Run all</button>
        <button className="act" disabled={!p.sliced} style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}><IconC name="box" size={13} />Preview</button>
        <span style={{ flex: 1 }} />
        <div className="pl-seg">
          <button data-on={mode === 'spiral'} onClick={() => setMode('spiral')}>Spiral</button>
          <button data-on={mode === 'layer'} onClick={() => setMode('layer')}>Layer</button>
        </div>
      </div>

      {/* status banner */}
      {locked ? (
        <div className="cci-notice" style={{ fontSize: 12, display: 'flex', alignItems: 'center', gap: 8 }}>
          <IconC name="sliders" size={14} />Review <b style={{ color: 'var(--color-heading)' }}>Settings</b> once to unlock the workflow.
        </div>
      ) : p.busy ? (
        <div className="cci-card" style={{ padding: 10 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 7 }}>
            <span className="pl-eyebrow">Slicing</span><span className="pl-mono" style={{ fontSize: 12, color: 'var(--cci-yellow)' }}>{Math.round(p.prog * 100)}%</span>
          </div>
          <div className="pl-prog"><i style={{ width: `${Math.round(p.prog * 100)}%` }} /></div>
        </div>
      ) : p.sent ? (
        <div className="cci-notice" style={{ fontSize: 12, display: 'flex', alignItems: 'center', gap: 8 }}>
          <IconC name="check" size={14} style={{ color: 'var(--color-success)' }} />Sent to RoboDK — <b style={{ color: 'var(--color-heading)' }}>review in simulation before running.</b>
        </div>
      ) : (
        <div className="cci-notice" style={{ fontSize: 12, display: 'flex', alignItems: 'center', gap: 8 }}>
          <IconC name="check" size={14} style={{ color: 'var(--color-success)' }} />{p.sliced ? 'Slice ready — analyze or send.' : 'Geometry at origin — ready to slice.'}
        </div>
      )}

      {/* 3-up pipeline */}
      <div className="mc-pipe">
        <button className="mc-pstep" data-state={pstate(p.sliced, !p.sliced)} disabled={locked || p.busy} onClick={p.runSlice}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}><span className="n">01</span>{p.sliced ? <IconC name="check" size={14} style={{ color: 'var(--color-success)' }} /> : <IconC name="scissors" size={14} style={{ color: 'var(--color-text-muted)' }} />}</div>
          <div className="t">Slice</div>
        </button>
        <button className="mc-pstep" data-state={pstate(p.analyzed, p.sliced && !p.analyzed)} disabled={!p.sliced || p.busy} onClick={p.runAnalyze}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}><span className="n">02</span>{p.analyzed ? <IconC name="check" size={14} style={{ color: 'var(--color-success)' }} /> : <IconC name="gauge" size={14} style={{ color: 'var(--color-text-muted)' }} />}</div>
          <div className="t">Analyze</div>
        </button>
        <button className="mc-pstep" data-state={pstate(p.sent, p.sliced && !p.sent)} disabled={!p.sliced || p.busy} onClick={p.runSend}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}><span className="n">03</span>{p.sent ? <IconC name="check" size={14} style={{ color: 'var(--color-success)' }} /> : <IconC name="send" size={14} style={{ color: 'var(--color-text-muted)' }} />}</div>
          <div className="t">Send</div>
        </button>
      </div>

      {/* stat tiles */}
      <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 8 }}>
        <MCStat v={p.sliced ? fmtC(p.frames) : '—'} k="Robot frames" tone={p.sliced ? 'ok' : ''} />
        <MCStat v={p.sliced ? p.layers : '—'} k="Layers" />
        <MCStat v={p.analyzed ? p.issues : '—'} k="Risk zones" tone={p.analyzed ? 'warn' : ''} />
        <MCStat v={p.sliced ? `~${p.estMin}m` : '—'} k="Est. print" />
      </div>

      {/* build volume + analysis */}
      <div className="cci-card" style={{ padding: 11 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
          <span className="pl-eyebrow">Build volume</span>
          <span className={'badge ' + (fits ? 'badge-success' : 'badge-warning')}>{fits ? 'Within cell' : 'Check fit'}</span>
        </div>
        <div className="pl-mono" style={{ fontSize: 13, color: 'var(--color-heading)' }}>{cfg.bvW} × {cfg.bvD} × {cfg.bvH} <span style={{ color: 'var(--color-text-muted)', fontSize: 11 }}>mm</span></div>
      </div>

      <div>
        <Tabs tabs={['Clay', 'Robot', 'Both']} active={p.channel} onChange={p.setChannel} style={{ paddingInline: 0 }} />
        {p.analyzed && (
          <div style={{ marginTop: 8 }}>
            <div className="pl-legend" />
            <div style={{ display: 'flex', justifyContent: 'space-between', marginTop: 4 }}>
              <span className="pl-eyebrow" style={{ color: 'var(--color-success)' }}>Safe</span>
              <span className="pl-eyebrow">{p.channel} channel</span>
              <span className="pl-eyebrow" style={{ color: 'var(--color-danger)' }}>Sag risk</span>
            </div>
          </div>
        )}
      </div>

      {/* config readout */}
      <div className="cci-card" style={{ padding: '4px 12px' }}>
        {[['Preset', cfg.preset], ['Bead ⌀', `${fmtC(preset.bead, 1)} mm`], ['Layer height', `${fmtC(cfg.layerHeight, 1)} mm`], ['Frame spacing', `${fmtC(cfg.frameSpacing, 1)} mm`], ['Nozzle', cfg.nozzle], ['Feed rate', `${cfg.feedRate} mm/s`]].map(([k, v]) => (
          <div key={k} className="mc-row"><span className="k">{k}</span><span className="v">{v}</span></div>
        ))}
      </div>

      {/* console */}
      <div className="pl-console" style={{ marginTop: 'auto' }}>
        {(p.log.length ? p.log : [{ t: 'ready', s: 'idle' }]).slice(-3).map((l, i) => (
          <div key={i} className={'pl-logline' + (l.s === 'warn' ? ' warn' : '')}>
            <span className="pl-caret">› </span>{l.s === 'ok' || l.s === 'warn' ? <b>{l.t}</b> : l.t}
          </div>
        ))}
      </div>
    </div>
  );
}

window.PanelConsole = PanelConsole;
