/* app.jsx — wires tweaks + shared pipeline + design canvas. */

const { DEFAULTS, usePipeline } = window.CCL;
const { RhinoViewport } = window.CCLScene;
const { PanelRail, PanelConsole, SettingsDialog } = window;
const { useTweaks, TweaksPanel, TweakSection, TweakRadio, TweakSelect } = window;

const TWEAK_DEFAULTS = /*EDITMODE-BEGIN*/{
  "panelWidth": "wide",
  "accent": "med",
  "mode": "spiral",
  "density": "regular",
  "workflow": "unlocked"
}/*EDITMODE-END*/;

const WIDTHS = { narrow: 340, wide: 404 };

function App() {
  const [t, setTweak] = useTweaks(TWEAK_DEFAULTS);
  const [cfg, setCfg] = React.useState(DEFAULTS);
  const [settingsOpen, setSettingsOpen] = React.useState(false);

  const mode = t.mode;
  const pipe = usePipeline(cfg, t.workflow, mode);
  const panelW = WIDTHS[t.panelWidth] || 404;

  const setMode = (m) => setTweak('mode', m);
  const setPreset = (k) => setCfg(c => ({ ...c, preset: k }));
  const openSettings = () => setSettingsOpen(true);
  const applySettings = (d) => {
    setCfg(c => ({ ...c, ...d }));
    if (d.mode && d.mode !== mode) setTweak('mode', d.mode);
    if (t.workflow === 'locked') setTweak('workflow', 'unlocked');
    setSettingsOpen(false);
  };

  const panelProps = { pipe, cfg, mode, setMode, setPreset, onOpenSettings: openSettings, accent: t.accent };

  const { DesignCanvas, DCSection, DCArtboard } = window;

  return (
    <div data-density={t.density} data-accent={t.accent} style={{ position: 'fixed', inset: 0 }}>
      <DesignCanvas>
        <DCSection id="context" title="In context" subtitle="Docked in the Rhino 8 perspective viewport">
          <DCArtboard id="rhino" label="Rhino 8 · Clay3DP docked" width={1180} height={860}>
            <div style={{ width: 1180, height: 860 }}>
              <RhinoViewport cfg={cfg} mode={mode} analyzed={pipe.analyzed} busy={pipe.busy}
                dockWidth={panelW} dock={<PanelRail {...panelProps} />} />
            </div>
          </DCArtboard>
        </DCSection>

        <DCSection id="directions" title="Panel layout directions" subtitle="Two takes on the same workflow — both live">
          <DCArtboard id="rail" label="A · Workflow rail" width={panelW} height={860}>
            <div style={{ width: panelW, height: 860, border: '1px solid var(--color-border)' }}>
              <PanelRail {...panelProps} />
            </div>
          </DCArtboard>
          <DCArtboard id="console" label="B · Mission control" width={452} height={980}>
            <div style={{ width: 452, height: 980, border: '1px solid var(--color-border)' }}>
              <PanelConsole {...panelProps} />
            </div>
          </DCArtboard>
        </DCSection>

        <DCSection id="settings" title="Settings dialog" subtitle="Pipeline configuration — Clay, Toolpath, Robot, Build Volume">
          <DCArtboard id="set" label="Settings" width={900} height={620}>
            <div style={{ width: 900, height: 620, position: 'relative', background: 'var(--cci-gradient)' }}>
              <SettingsDialog cfg={cfg} mode={mode} embedded onApply={applySettings} onClose={() => {}} />
            </div>
          </DCArtboard>
        </DCSection>
      </DesignCanvas>

      {settingsOpen && (
        <div style={{ position: 'fixed', inset: 0, zIndex: 9000 }}>
          <SettingsDialog cfg={cfg} mode={mode} onApply={applySettings} onClose={() => setSettingsOpen(false)} />
        </div>
      )}

      <TweaksPanel>
        <TweakSection label="Layout" />
        <TweakRadio label="Panel width" value={t.panelWidth} options={['narrow', 'wide']} onChange={v => setTweak('panelWidth', v)} />
        <TweakRadio label="Density" value={t.density} options={['compact', 'regular', 'comfy']} onChange={v => setTweak('density', v)} />
        <TweakSection label="Style" />
        <TweakRadio label="Yellow accent" value={t.accent} options={['low', 'med', 'high']} onChange={v => setTweak('accent', v)} />
        <TweakSection label="State" />
        <TweakRadio label="Slice mode" value={t.mode} options={['spiral', 'layer']} onChange={v => setTweak('mode', v)} />
        <TweakSelect label="Workflow" value={t.workflow} options={[{ value: 'locked', label: 'Locked (pre-settings)' }, { value: 'unlocked', label: 'Unlocked' }, { value: 'busy', label: 'Mid-slice' }]} onChange={v => setTweak('workflow', v)} />
      </TweaksPanel>
    </div>
  );
}

ReactDOM.createRoot(document.getElementById('root')).render(<App />);
