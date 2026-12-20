# Handoff: CCL_Clay3DP — Plugin Window Redesign (CyberCraft Institute theme)

> **Design brief from before the redesign, kept for reference.** The panel
> was built from it in v1.3.0-alpha; the Settings dialog still has the old
> look. Behaviour has changed since (for example, Settings no longer has to
> be reviewed every session). For today's plugin see the
> [README](../../README.md) and [ARCHITECTURE](../../ARCHITECTURE.md).

## Overview

This package redesigns the **CCL_Clay3DP** Rhino 8 plugin's UI — the dockable
workflow **panel** and the **Settings dialog** — to match the **CyberCraft
Institute (CCI) design system**: dark theme, one yellow accent (`#ffed00`),
Outfit + IBM Plex Mono type, square corners, frosted panels.

The redesign keeps **100% of existing functionality** and the existing
workflow logic. It only changes the **look** and the **organization** of the
controls. Nothing about the slicer, analyzer, RoboDK integration, or settings
model changes.

The plugin's job is unchanged: pick a Rhino geometry → **Slice** → **Analyze**
→ **Send to RoboDK**, configured through a **Settings** dialog, with the
workflow gated until Settings has been reviewed once.

---

## About the design files

The files in `prototype/` are a **design reference built in HTML/React** — a
runnable, interactive prototype that demonstrates the intended **look and
behavior**. They are **NOT** code to ship.

**The target is the real plugin, which is C# using Eto.Forms** (the same
toolkit the current `CCL_Clay3DPPanel.cs` and `SettingsDialog.cs` already use).
Your task is to **recreate this design in Eto.Forms inside the existing
plugin** — reusing the existing event handlers and settings model, and adding a
small theming layer + a handful of custom-drawn controls to achieve the CCI
look.

> Run the prototype to feel the interactions: open `prototype/index.html`
> (or the copy at the project root). It uses a "design canvas" to show the
> panel **docked in a mock Rhino viewport**, **two panel layout directions**
> side by side, and the **Settings dialog**. A floating **Tweaks** panel toggles
> panel width, density, accent intensity, slice mode, and workflow state — these
> are *exploration controls for the design*, not features to build.

### What is NOT part of this work
- **The 3D clay viewport scene** in the prototype (the vase, build-volume box,
  RGB gizmo, grid) represents **Rhino's own viewport**, which the plugin already
  draws via baked geometry/layers. Do **not** rebuild it in the panel. It's in
  the mock only to show context.

---

## Fidelity

**High-fidelity.** Colors, typography, spacing, copy, and states are final.
Recreate the panel and dialog faithfully using Eto.Forms. Where Eto can't match
a web effect exactly (see *Eto.Forms reality check*), approximate per the notes.

---

## Annotated screenshots

Numbered callouts map to the per-screen legends; full specs are in the
*Screens* sections below.

**Panel — Workflow Rail (Direction A, recommended):**

![Workflow Rail panel](screenshots/panel.png)

**Settings dialog (4 groups):**

![Settings dialog](screenshots/settings.png)

**Panel — Mission Control (Direction B, optional):**

![Mission Control panel](screenshots/console.png)

**Docked in Rhino 8 (context — the 3D viewport is Rhino's own, not built here):**

![Docked in Rhino](screenshots/context.png)

---

## Target environment & constraints

| | |
|---|---|
| UI toolkit | **Eto.Forms** (Rhino 8's cross-platform UI layer) — already in use |
| Runtime | Rhino 8, **.NET Framework 4.8** |
| Files to change | `CCL_Clay3DP/UI/CCL_Clay3DPPanel.cs`, `CCL_Clay3DP/Settings/SettingsDialog.cs` |
| Files to add | A theme helper (`UI/CciTheme.cs`) + custom controls (`UI/Controls/*.cs`) |
| Logo asset | `CC-logo/` embedded resource already exists (`CCL_Clay3DP.CCLogo.png`) — reuse it |
| Don't touch | `Core/`, `Analysis/`, `Zigzag/`, `RoboDK/`, `Models/` — backend is unchanged |

### Eto.Forms reality check (read before estimating)
- Eto's stock `Button` cannot reliably render the CCI button (square, flat ink
  fill, **3px yellow underbar**, uppercase + letter-spacing) cross-platform.
  **Build a `CciButton : Drawable`** that paints it and handles hover/click.
  Same approach for the **segmented control**, **frosted card**, **rail node**,
  **toggle switch**, **badge**, **progress bar**, and **stat tile**. Most of the
  look lives in ~6 small custom `Drawable` controls + a color/font helper.
- **Gradients on a panel background** aren't first-class. Either paint the
  `#60606a → #0e0e10` vertical gradient in a host `Drawable`'s `Paint`, or use a
  flat `#0e0e10` background (acceptable — the gradient is subtle).
- **`backdrop-filter` blur does not exist** in Eto. For the Settings dialog and
  any popovers, use a **solid near-opaque dark fill** (`rgb(20,20,22)` ≈
  `#141416`) instead of frosted glass. Visually close enough.
- **Custom fonts (Outfit, IBM Plex Mono) may not be installed** on user
  machines. Embed the `.woff2`/`.ttf` as resources and load them, or fall back:
  Outfit → **Segoe UI** (Win) / system sans; IBM Plex Mono → **Consolas** /
  system mono. Centralize this in `CciTheme.Sans()` / `CciTheme.Mono()`.
- Letter-spacing/uppercase: Eto has no letter-spacing. Apply `.ToUpper()` to
  label text and accept default tracking, or hand-space in `Drawable` text if
  you want the exact look on buttons/eyebrows.

---

## Design tokens (exact values)

### Colors
| Token | Value | Use |
|---|---|---|
| `bg` | `#0E0E10` | window / panel background |
| `gradient` | `#60606A` → `#0E0E10` (vertical) | optional panel bg |
| `surface` | `rgba(255,255,255,0.04)` | cards / panels |
| `surface-alt` | `rgba(255,255,255,0.07)` | stat tiles, hover |
| `border` (hairline) | `rgba(255,255,255,0.16)` | all card/control borders |
| `input-bg` | `rgba(255,255,255,0.06)` | text fields, steppers |
| `input-border` | `rgba(255,255,255,0.28)` | field borders |
| `text` | `#C7C7CD` | body text |
| `heading` | `#F4F4F6` | headings, values |
| `muted` | `#A4A4AC` | secondary / meta |
| `accent` (yellow) | `#FFED00` | underbar, active state, highlights |
| `accent-soft` | `rgba(255,237,0,0.14)` | active fills, tinted chips |
| `on-accent` / `on-primary` | `#111114` | dark text on yellow / on light button |
| `primary` (light ink) | `#F4F4F6` | primary button fill |
| `success` (green) | `#4ADE80` | status only (done, "safe") |
| `danger` (red) | `#FF6B6B` | status only (errors, "sag risk") |
| `overlay-bg` | `rgba(0,0,0,0.65)` → use `#141416` in Eto | dialog surface |

> Yellow is the **only** brand accent — used sparingly (underbar on the primary
> button, active segment/tab, active rail node, eyebrows at high accent). Green
> and red are **status only**, never a second brand color. The "accent
> intensity" Tweak in the prototype is a design exploration; ship the **medium**
> level (default).

### Eto color helper
```csharp
// alpha colors: new Eto.Drawing.Color(r,g,b,a) with 0..1 floats
static readonly Color Bg        = Color.FromArgb(0x0E,0x0E,0x10);
static readonly Color Heading   = Color.FromArgb(0xF4,0xF4,0xF6);
static readonly Color Body      = Color.FromArgb(0xC7,0xC7,0xCD);
static readonly Color Muted     = Color.FromArgb(0xA4,0xA4,0xAC);
static readonly Color Accent    = Color.FromArgb(0xFF,0xED,0x00);
static readonly Color OnAccent  = Color.FromArgb(0x11,0x11,0x14);
static readonly Color Success   = Color.FromArgb(0x4A,0xDE,0x80);
static readonly Color Danger    = Color.FromArgb(0xFF,0x6B,0x6B);
static readonly Color Border    = new Color(1f,1f,1f,0.16f);
static readonly Color Surface   = new Color(1f,1f,1f,0.04f);
static readonly Color InputBg   = new Color(1f,1f,1f,0.06f);
static readonly Color InputBdr  = new Color(1f,1f,1f,0.28f);
static readonly Color AccentSoft= new Color(1f,0.93f,0f,0.14f);
```

### Typography
- **Sans:** Outfit — headings/values **600**, body **400**, UI labels 500.
- **Mono:** IBM Plex Mono **400/500** — all numbers, IDs, statuses, dimensions,
  timestamps, log lines.
- **Scale (px):** xs **12**, sm **14**, base **16**, lg **18**, xl **22**.
  In the compact panel, body sits at 11–13px; values 15–22px.
- **Eyebrows / labels / button text:** UPPERCASE, letter-spacing ~0.06–0.12em
  (approximate in Eto), `font-size 10–11px`, weight 500–600, color = muted.
- Headings line-height ~1.2, body ~1.6.

### Spacing, radius, elevation
- Spacing scale (px): **4, 8, 12, 16, 24, 32, 48**. Panel padding 14px
  (regular density). Gaps between sections 12px.
- **Radius: 0 everywhere** (square corners). Only the circular logo stays round.
- Shadows: in-panel cards `0 1px 2px rgba(0,0,0,.25)`; dialog `0 6px 24px
  rgba(0,0,0,.35)`. (Eto shadow support is limited — a hairline border is the
  primary separator; shadows are optional.)
- Borders are the workhorse: **1px hairline** `rgba(255,255,255,0.16)`. Inputs
  use brighter `rgba(255,255,255,0.28)`. The accent appears as a **3px underbar**
  on the primary button and a 2–3px underline on active tabs/segments — never as
  a full border.

---

## The two layout directions — pick one to ship

The prototype shows two takes on the same workflow:

- **Direction A — "Workflow Rail"** (narrow, ~340–404px wide). A vertical,
  numbered `01 Slice → 02 Analyze → 03 Send` rail with a material summary card
  and a status console. **This is the recommended one to ship** — it matches the
  plugin's existing **narrow docked panel** form factor.
- **Direction B — "Mission Control"** (wider, ~452px). A dashboard: top action
  toolbar, 3-up pipeline, stat tiles, build-volume readout, config table, tabs.
  Better for a **wide or floating** window. Optional / future.

**Recommendation:** implement **Direction A** as the dockable
`CCL_Clay3DPPanel`. Borrow B's **stat tiles** and **build-volume fit badge** if
you want richer readouts. The rest of this doc details A, with B noted where
useful.

---

## Screen 1 — Dockable panel (Direction A: Workflow Rail)

Replaces the current `BuildUI()` stack in `CCL_Clay3DPPanel.cs`
(Settings button → dividers → 1.Slice → Analyze row → Send → Run All →
Preview → status/detail).

**Container:** vertical stack, panel padding 14px, 12px gaps, background
`#0E0E10`. Width follows the dock (~340–404px). Sections top→bottom:

### 1. Header row
- Left: **logo lockup** — 26px circular CC logo + wordmark **"Clay3DP"** where
  "3DP" is yellow (`#FFED00`), Outfit 600, 16px, heading color for "Clay".
- Right: a **"Alpha 1.2"** badge (warning style: yellow text `#FFED00`, 1px
  border `rgba(255,237,0,0.5)`, uppercase 9px) + a **gear icon button**
  (30×30, hairline border, `sliders` icon) that opens Settings.
- Maps to: existing **Settings** button → now the gear. Keep `OnSettingsClick`.

### 2. Material summary card (button)
A clickable frosted card (`surface` fill, hairline border) that **opens
Settings**. Contents:
- Eyebrow "CLAY MATERIAL" + a `chevron-right` on the right.
- A 12px color swatch (preset color) + preset name (e.g. **Stoneware**), 15px
  heading 600.
- Mono meta row: `⌀3.0mm  ·  35° max  ·  +12% shrink` (muted, 11px IBM Plex Mono).
- Pulls from `_settings.Clay` (PresetName, BeadDiameter, MaxOverhangAngle,
  EnableShrinkageCompensation, ShrinkagePercent).

### 3. Preset chips + mode segmented
- Row of chips: **Porcelain / Stoneware / Earthenware** (uppercase 11px,
  hairline border; active chip = yellow border + `accent-soft` fill). Sets
  `_settings.Clay.PresetName` (same effect as the Settings preset dropdown via
  `ClayPresets.Get`).
- Below: a **segmented control** `Spiral slice | Layer slice` (active segment =
  yellow fill, dark text). Sets `_settings.Helix.SpiralSlice`. Switching modes
  must keep the existing behavior (next Slice clears the other mode's layers).

### 4. Workflow rail (the core)
A 2-column layout: **gutter** (numbered node + vertical connector line) +
**body**. Three steps:

| Node | Title | Icon | Body |
|---|---|---|---|
| `01` | **Slice** | scissors | Sub: `Vase spiral · 2.0mm layer · CCW`. Primary block button **"Pick geometry & slice"**. While running: a **progress bar** + mono `Slicing contours… 62%`. When done: a frosted mini-card with three mono stats — **frames** (green), **layers**, **skirt mm**. |
| `02` | **Analyze** | gauge | Sub: `Printability heatmap on the mesh`. A segmented **Clay / Robot / Both** channel selector. Ghost block button **"Analyze printability"**. When done: a **heatmap legend bar** (green→yellow→red) + a `N risk zones` warning badge with "Safe"/"Sag risk" end labels. |
| `03` | **Send to RoboDK** | send | Sub: `Nozzle T10 · 40mm/s · S200`. Primary block button **"Send to RoboDK"**. When sent: a yellow-bar **notice** "3DP_Template regenerated — review in RoboDK before running." |

**Node states:** idle (hairline border, muted number) · active (yellow border,
yellow number) · done (green border, green check) · locked (whole step 50%
opacity). The connector line is a 1px hairline between nodes.

Maps to existing handlers: `OnSliceClick`→`RunPipeline`, `OnAnalyzeClick`
(+ `_analysisChannel`), `OnSendToRoboDKClick`. Keep all of them.

### 5. Secondary actions
A 2-button row of **ghost** block buttons: **"Run all"** (zap icon →
`OnRunAllClick`) and **"Preview clay"** (box icon → `OnPreviewClayModelClick`).

### 6. Status console
A dark inset block (`rgba(0,0,0,0.32)`, hairline border) showing the last ~4
status lines as a **terminal log** — IBM Plex Mono 11px, each line prefixed with
a yellow `›`. Success/active lines in green, warnings in yellow. This replaces
`_statusLabel` + `_detailLabel`; feed it from `SetStatus`/`SetDetail`. Example
lines: `› translated 84.2mm to origin`, `› spiral slice complete · 1,240 frames`,
`› Clay heatmap · 3 risk zones flagged`.

### Panel states (drive from existing gating)
- **Locked** (`_settingsReviewed == false`): steps 01–03 at 50% opacity and
  disabled; console shows `› Open Settings to begin`. Only the gear/Settings and
  material card are active. (Existing `_gatedControls` already enforce enable
  state — just restyle.)
- **Unlocked / ready:** step 01 active.
- **Busy (mid-slice):** step 01 shows the progress bar; other actions disabled.
- After slice/analyze/send: corresponding nodes flip to **done** (green check).

---

## Screen 2 — Panel (Direction B: Mission Control) — optional

Wider dashboard variant. Implement only if you want a wide/floating window.
Components: header + `Settings / Run all / Preview` **action toolbar** and a
`Spiral | Layer` segmented; a **status banner** (notice); a **3-up pipeline**
of card-buttons (01/02/03); a 2×2 grid of **stat tiles** (Robot frames · Layers
· Risk zones · Est. print, mono values); a **build-volume card** with a
green/yellow fit badge and `400 × 400 × 1000 mm`; a **Clay/Robot/Both tab
strip** + legend; a **config table** (Preset, Bead ⌀, Layer height, Frame
spacing, Nozzle, Feed rate); a **console** log. Same handlers/state as A.

---

## Screen 3 — Settings dialog

Replaces `SettingsDialog.cs`'s 3-column GroupBox layout. Same fields, regrouped
into **4 titled groups in a 2×2 grid**, on a dark `#141416` surface.

**Header band:** 30px CC logo + **"CyberCraft Lab · 3DP interface"** (15px
heading 600) with eyebrow **"PIPELINE CONFIGURATION"**, an "Alpha 1.2" badge,
and a close (`x`) button.

**Groups** (each = titled card; title is an icon + uppercase 11px label with a
yellow icon; body is a stack of label/control rows):

1. **Clay material** (droplet icon)
   - Preset — **segmented** Porcelain/Stoneware/Earthenware (was a dropdown).
   - Bead diameter (mm), Max overhang (deg), Material density (g/cm³) — shown as
     preset-derived/read-only steppers (they follow the preset; `ClayPresets`).
   - Water added (%), **Shrinkage compensation** toggle, Total shrinkage (%)
     (disabled unless toggle on).
2. **Toolpath** (scissors icon)
   - Slice mode segmented (Spiral/Layer), Layer height (mm), Frame spacing (mm),
     Direction segmented (CCW/CW), **Outer wall bracing** toggle (enabled only
     in Layer mode), Bracing contact points (enabled only when bracing on),
     **Sinusoidal bracing** toggle, **Base raft** toggle, Base layer count.
3. **Robot / extruder** (bot icon)
   - Feed rate (mm/s), Travel speed (mm/s), Spindle S value, Nozzle tool
     segmented (T10/T11/T12), Project name (text field).
4. **Build volume** (box icon)
   - Width (X), Depth (Y), Height (Z) in mm + a yellow-bar notice: "Centered on
     world origin · CCL-ALTAR-01 default 400 × 400 × 1000."

**Footer:** `Import…` and `Export…` as compact ghost actions (left), `Cancel`
(ghost) + **`Save changes`** (primary, yellow underbar) on the right.

**Controls to build/restyle:**
- **Number stepper** (`set-num`): a bordered group of `–`, a right-aligned mono
  value, `+`, and a unit label. `–/+` hover = yellow fill. (Eto `NumericStepper`
  is hard to restyle — a custom `CciStepper` Drawable is cleaner; clamp to the
  same min/max/step the current dialog uses.)
- **Toggle switch** (`pl-switch`): 36×20 track; off = `input-bg` + muted knob;
  on = `accent-soft` track + yellow knob slid right.
- **Segmented**, **card**, **badge**, **notice** as in the panel.

**Keep all existing dialog logic:** `LoadValues`/`SaveValues`/
`ApplyDialogToSettings`, preset application (`OnPresetChanged`), enable/disable
rules (`UpdateToolpathFieldsEnabled`, `UpdateBaseFieldsEnabled`,
`UpdateShrinkageFieldsEnabled`), Import/Export (`OnImportClick`/`OnExportClick`
via `SettingsManager`), and the modal returns `bool`.

### Warning modal (preserve)
The existing **"Spiral follows curve normal"** warning
(`ConfirmSpiralCurveNormalWarning`) must stay. Restyle it as a CCI dialog: dark
`#141416` surface, a **red** `W A R N I N G !` header (`#FF6B6B`, bold, 16px),
the body text unchanged, `Cancel` (safe default) + `Continue anyway`. Same for
the **layer-height > bead-diameter** and **build-volume overflow** message
boxes — use red-accented notices/dialogs.

---

## Interactions & behavior (unchanged logic, restyled)

| Action | Trigger | Existing handler | Notes |
|---|---|---|---|
| Open Settings | gear / material card | `OnSettingsClick` | first successful review unlocks workflow (`_settingsReviewed`) |
| Pick & slice | step 01 button | `OnSliceClick` → `RunPipeline` | shows progress meter; auto-translate to origin; mode-aware |
| Analyze | step 02 button | `OnAnalyzeClick` | uses channel (Clay/Robot/Both); recolors mesh heatmap |
| Send to RoboDK | step 03 button | `OnSendToRoboDKClick` | blocked if last slice out of build volume |
| Run all | ghost button | `OnRunAllClick` | |
| Preview clay | ghost button | `OnPreviewClayModelClick` | |
| Switch preset | chips | sets `Clay.PresetName` (`ClayPresets.Get`) | |
| Switch mode | segmented | sets `Helix.SpiralSlice` | next slice clears other mode's layers |
| Import / Export | dialog footer | `OnImportClick` / `OnExportClick` | JSON round-trip via `SettingsManager` |

**Status feed:** route `SetStatus`/`SetDetail` text into the console log instead
of two labels. Keep the existing progress meter calls
(`Rhino.UI.StatusBar.*`) for the Rhino status bar; mirror percent into the
panel's step-01 progress bar.

**Transitions:** fast and restrained (120–130ms color/border) — matches CCI.
Optional; Eto animation is manual, so static state changes are fine.

---

## State management (already exists — map, don't rebuild)

All state lives in `CCL_Clay3DPPanel` / `PipelineSettings` already:
- `_settings` (`PipelineSettings`: Clay, Helix, Robot, BuildVolume, Base, Height)
- `_settingsReviewed` + `_gatedControls` → **locked vs unlocked** panel state.
- `_lastResult` (`SpiralResult`) → drives the **done** state + frame/layer/issue
  readouts (`SetDetail(frames, issues)`).
- `_analysisChannel` selection → the **Clay/Robot/Both** segmented value.
- `_lastSliceOutOfBounds` → **Send disabled / warning**.

The redesign adds **no new state** — it's a presentation of the above.

---

## Mapping: redesign element → existing code

| Redesign element | Current code it replaces / uses |
|---|---|
| Header gear + material card | `settingsButton` / `OnSettingsClick` |
| Preset chips | Settings `_presetDropDown` / `ClayPresets` |
| Mode segmented | Settings `_spiralSliceCheck` (`Helix.SpiralSlice`) |
| Step 01 Slice button + progress + stats | `sliceButton` / `OnSliceClick`, status meter, `SetDetail` |
| Step 02 Analyze + channel | `analyzeButton` + `_analysisChannel` / `OnAnalyzeClick` |
| Step 03 Send + notice | `sendButton` / `OnSendToRoboDKClick` |
| Run all / Preview ghost buttons | `runAllButton` / `previewClayModelButton` |
| Console log | `_statusLabel` + `_detailLabel` |
| Settings 4 groups | `clayGroup` / `spiralGroup` / `robotGroup`+`toolGroup` / `buildVolumeGroup` |
| Steppers / toggles / segmented | `NumericStepper` / `CheckBox` / `DropDown` in `SettingsDialog` |
| Warning modal | `ConfirmSpiralCurveNormalWarning` |

---

## Suggested implementation plan

1. **`UI/CciTheme.cs`** — color constants, `Sans()`/`Mono()` font helpers (with
   fallbacks + optional embedded-font loading), and shared metrics (padding,
   hairline pen).
2. **`UI/Controls/`** custom `Drawable`s: `CciButton` (primary/ghost),
   `CciSegmented`, `CciCard`, `CciBadge`, `CciToggle`, `CciStepper`,
   `CciProgress`, `CciConsole`, `CciRailNode`. Each ~40–120 lines.
3. **Rebuild `CCL_Clay3DPPanel.BuildUI()`** with the rail layout using those
   controls, wiring to the **existing** handlers. Replace status labels with the
   console.
4. **Rebuild `SettingsDialog.BuildUI()`** as the 4-group grid using the same
   controls; keep `LoadValues`/`SaveValues`/enable-rules/Import-Export intact.
5. Restyle the **warning + message dialogs**.
6. Test in Rhino (build → `_PlugInManager` → Install) on Win and macOS; verify
   gating, slice progress, mode switching, analyze channels, send-block, and
   Settings round-trip behave exactly as before.

---

## Assets
- **Logo:** reuse the embedded `CCL_Clay3DP.CCLogo.png` (already loaded by
  `PluginIcon` and the Settings header). A copy is in `prototype/assets/cci-logo.png`.
- **Icons:** the prototype uses inline 2px-stroke **Lucide**-style SVG icons
  (`sliders, scissors, gauge, send, zap, box, check, chevron-right, x, droplet,
  bot, upload, download`). For Eto, either render small SVGs to bitmaps or draw
  simple glyphs; the CCI system standardizes on **Lucide** (2px outline). Icons
  inherit text color.
- **Fonts:** Outfit + IBM Plex Mono (Google Fonts). Embed or fall back per the
  reality-check note.

---

## Files in this bundle

```
design_handoff_clay3dp_window/
├─ README.md                  ← this file (self-sufficient spec)
├─ screenshots/               ← annotated renders of each screen
│  ├─ panel.png               ← Workflow Rail (Direction A)
│  ├─ settings.png            ← Settings dialog
│  ├─ console.png             ← Mission Control (Direction B)
│  └─ context.png             ← docked in Rhino 8
└─ prototype/                 ← runnable HTML/React design reference
   ├─ index.html              ← open this to view the design (uses the CCI _ds bundle at project root)
   ├─ app.jsx                 ← canvas wiring + Tweaks + shared workflow state
   ├─ shared.jsx              ← icons, clay presets, defaults, the usePipeline() workflow hook
   ├─ scene.jsx               ← Rhino window chrome + clay viewport (CONTEXT ONLY — do not build)
   ├─ panel-rail.jsx          ← Direction A — Workflow Rail (recommended panel)
   ├─ panel-console.jsx       ← Direction B — Mission Control (optional)
   ├─ settings.jsx            ← Settings dialog redesign
   ├─ plugin.css              ← all redesign CSS (exact colors, spacing, control styling)
   └─ assets/cci-logo.png     ← CC signet logo
```

> **Drop-in:** this whole folder is ready to commit to the repo (e.g. under
> `docs/ui-redesign/`). The image links above are relative, so the README
> renders with its screenshots on GitHub.

> The prototype loads the CCI design-system tokens/classes from the bound
> design system at the **project root** (`_ds/…`). To run it, open the root
> `index.html` (the `prototype/` copy is for reading the source). Every token
> value you need is also listed in **Design tokens** above, so the README is
> self-sufficient even without running it.

## Reference: original plugin source
The current implementation to modify lives in the public repo
**`CyberCraftLab/CCL_Clay3DP`** — primarily `CCL_Clay3DP/UI/CCL_Clay3DPPanel.cs`
and `CCL_Clay3DP/Settings/SettingsDialog.cs`. The redesign preserves their
public behavior and the `PipelineSettings` model entirely.
