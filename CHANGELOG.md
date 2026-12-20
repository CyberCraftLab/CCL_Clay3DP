# Changelog

All notable changes to **CCL_Clay3DP** are recorded here.
Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/);
versioning is [Semantic](https://semver.org/) with an `-alpha` suffix
while the plugin is pre-release.

## [Unreleased]

### Added

- **GitHub builds and tests the plugin** on every pull request: the build,
  tests for settings, presets and the RoboDK script, and the post
  processor's syntax. Slicing is not covered, because it needs Rhino.
- **Checks inside Rhino** for developers: `dotnet run` in `RhinoTests`
  compares the toolpaths of six parts with saved ones and goes through
  Send, Run all and Settings, without RoboDK.
- **Run all shows a summary before it sends.** Part size, layers, toolpath
  length, estimated print time, nozzle and warnings. Nothing goes to RoboDK
  until **Send to RoboDK** is clicked there; **Close** keeps the toolpath.
- **Analyze says how much is too steep**: the share of the surface steeper
  than the clay's max overhang, without the flat bottom and top. It replaces
  the "issues 0" that was always shown.
- **Settings warns while you type.** A layer height larger than the bead is
  marked in red and blocks OK, because it can't be sliced. An extruder speed
  below S50, a RoboDK or station file that isn't there and an empty station
  template are warnings only.

### Changed

- **The panel reports what RoboDK made of the toolpath.** Step 03 turns green
  only when the program is ready. A message appears when the program is
  incomplete, when RoboDK could not create one, or when the transfer failed.
  Before, the panel only said "Sent", and RoboDK's log called every good
  program a possible problem.
- **The panel is ready to use right away.** It no longer asks for Settings
  every session, only on a fresh install, when the saved settings can't be
  read, or when the layer height is larger than the bead. The steps also
  show travel speed, base and bracing.
- **Clay preset and Spiral / Layer changes in the panel are saved** and
  re-slice the part, like a change in Settings. Switching preset asks first
  if it would replace clay values you edited.
- **The panel fits a narrow dock** (from about 300 px) without sideways
  scrolling. The version badge is hidden when there is no room for it.
- **The "RoboDK out of sync" message appears once per send**, not on every
  settings change.
- **Code cleanup, no change to toolpaths, frames or RoboDK output.** The
  panel is split up: document output moved to `Baking/`, build-volume
  pop-ups to `UI/BuildVolumeDialog.cs`, sampling helpers to `Core/`.
  Duplicated slicing, layer, bracing and heatmap code is merged.
- **Default layer height is 2 mm** (was 4 mm, more than the default 3 mm
  bead, so a fresh install refused to slice). Saved settings keep their
  value.

### Fixed

- **Run all no longer sends the previous part.** It now stops when the
  pick is cancelled or the slice is refused.
- **Send to RoboDK refuses an outdated toolpath.** If the part, the
  slicing settings, the Spiral / Layer mode or the clay bead changed since
  the last slice, it asks for a new slice first.
- **A rounding error no longer blocks Send.** Parts could be refused for
  being "0.0 mm below the build plate". Anything more than 0.01 mm outside
  the build volume is still blocked.
- **Settings can't change while a slice is running** or waiting for an
  answer, and a second slice can't start.
- **Unreadable settings are no longer overwritten.** If `settings.json` is
  damaged, the plugin says so, and saving keeps the old file as
  `settings.unreadable-<date>.json`. A failed save is reported.
- **Cancel in Settings discards imported values.**
- **Build-volume changes stick** for settings files first saved before
  v1.2.0-alpha.
- **Apostrophes** in the project name or file paths no longer break
  Send to RoboDK.

### Removed

- The unused per-frame printability analyzer and the `MinLayerBondRatio`
  setting it read (the heatmap never used either). Existing
  `settings.json` files still load.

## [1.3.0-alpha] — 2026-12-16

New dock-panel UI, uniform-spacing toolpaths, configurable outer-wall
bracing, and retract handling plus re-tuned HSC smoothing in the KUKA
post processor.

### Added

- **CCI redesign of the dock panel ("Workflow Rail").** The panel is
  rebuilt top to bottom: header with logo, version badge and
  Settings; clay-material card; Porcelain / Stoneware / Earthenware
  preset chips; Spiral / Layer mode switch; numbered **01 Slice /
  02 Analyze / 03 Send to RoboDK** steps; Run all / Preview clay;
  and a status console. Same pipeline and gating as before; the
  steps show locked / active / done as the workflow progresses.
  - The Clay / Robot / Both analysis channel is now a segmented
    control instead of a dropdown.
  - Status and frame/issue counts go to the console (still echoed to
    the Rhino command line) instead of two labels.
  - Preset chips and the mode switch write straight to the in-memory
    settings; a preset only changes its preset-derived fields, like
    the Settings dialog.
- **Custom-drawn CCI controls** (`UI/CciTheme.cs`, `UI/Controls/`):
  button, segmented / chips, card, badge, toggle, stepper, progress
  bar, console and rail node. Toggle, stepper and progress bar are
  ready for the Settings dialog but not wired in yet.
- **`CciGallery` command**: preview window showing every control.
- **Version badge reads the plugin version** (`CciBadge.ForPluginVersion`):
  `1.3.0-alpha` shows as "Alpha 1.3.0"; bumping the csproj is enough.
- **Bracing contact points** (`Helix.BracingContactPoints`, default
  60, range 4–500, Issue #11): how many times the bracing touches the
  outer wall, independent of toolpath sampling density.
- **Sinusoidal bracing** (`Helix.SinusoidalBracing`, default off,
  Issue #11): a smooth cosine wave instead of the triangle zigzag,
  same contact count, gentler on robot acceleration.
- **Post processor: retract lookahead.** On a retract the extruder-off
  `S1` is moved `RETRACT_LOOKAHEAD_POINTS` (default 10) waypoints
  earlier so flow has stopped before lift-off, and the last active
  `S` value is re-issued before the first print point after the
  plunge. Source G-code can keep one `M3 S<n>` for the whole program.
  Retracts are detected by a MoveL feed-rate jump
  (`RETRACT_SPEED_RATIO`, default 1.3) because RoboDK's CNC import
  turns `G0` rapids into fast MoveL; MoveJ is kept as a fallback.
  The jump is measured against the established print speed
  (`PRINT_SPEED_STABLE_MOVES`, default 3 moves at one feed), not the
  previous move, so a print feed faster than the plugin's travel
  speed (e.g. print 30 / travel 20 mm/s) is not mistaken for a
  retract.
- `docs/ui-redesign/`: redesign handoff notes, React prototype and
  screenshots.

### Changed

- **Toolpath spacing is now set in millimetres** (`FrameSpacingMm`,
  default 10 mm, Issue #22), replacing the per-layer frame count.
  Spiral, layer-mode contours and bracing, skirt and base contours
  all sample at the same physical spacing, so bead density no longer
  depends on contour perimeter. Base infill keeps vertex sampling so
  its U-turn corners stay exact.
- **Spiral toolpath** walks each contour by arc length, with seams
  aligned to a shared centroid so the start column stays put across
  layers, and samples are projected onto the surface where it lies
  within half a layer height in Z (steep walls are hugged, near-flat
  regions fall back to the chord).
- **Bracing "french kiss" offset** (Issue #11): the bracing pattern
  shifts inboard by half a bead width, so the bracing bead overlaps
  the wall bead by W/2 for a real bond. Bead width comes from one
  helper, `ClayBeadGeometry.ComputeWidth` (W = D²/H).
- **Post processor HSC smoothing**: `#HSC ON [BSPLINE PATH_DEV 0.2000
  TRACK_DEV 5.0000]` (was 0.1 mm / 0.1).
- **Travel speed** (approach / retract, RoboDK `SpeedRapid`) is now in
  Settings → Robot / Extruder, and its default drops from 166.7 to
  **10 mm/s** (`F600`), the lab's slow plunge/retract convention.
  It was JSON-only before.
- CI: gitleaks secrets scan on every push and PR.

### Upgrade notes

- **Travel speed keeps your saved value.** Settings saved by an older
  version still hold 166.7 mm/s (or whatever was set in
  `settings.json`); only fresh installs get 10 mm/s. Check
  Settings → Robot / Extruder → Travel speed after updating.
- Saved settings from 1.2.x load fine, but the old frames-per-layer
  count is dropped and **frame spacing starts at the 10 mm default**.
  Check it in Settings before slicing.
- Copy the updated post processor into RoboDK's `Posts\` folder (see
  README), or toolpaths will be post-processed without the retract
  lookahead.
- Not yet lab-verified on the robot: the retract lookahead and a full
  Slice → Analyze → Send run with the new panel.

## [1.2.1-alpha] — 2026-05-03

Same-day polish release after 1.2.0-alpha. One real bug fix; the
rest is documentation and code cleanup with no user-visible
behaviour change.

### Fixed

- **Panel handler / timer leak across re-open**. The dock panel
  subscribes to `RhinoDoc.ReplaceRhinoObject` and constructs a
  `UITimer` in its constructor (the geometry-change auto-rebuild
  introduced in 1.2.0-alpha). If the user closed and re-opened
  the dock, the old subscription stayed attached to the disposed
  instance and would eventually fire on a disposed timer. Added
  a `Dispose(bool)` override that unsubscribes the event and
  disposes the timer.

### Changed

- `ARCHITECTURE.md` refreshed against the v1.2.0-alpha state.
  Section 3 slice-pipeline diagram redrawn to show `RunPipeline`
  as the single entry point with its three call sites
  (OnSliceClick, OnSettingsClick auto-rebuild, geometry-change
  debounce). `BuildVolumeSettings` class diagram switched to
  Width / Depth / Height with the computed `JsonIgnore`d
  XMin/XMax/YMin/YMax. Cached-state table adds the geometry-
  change recursion guard and debounce timer. Slice history
  filled in for 2f, 3, 5a, 5b, 5c. RoboDK callout updated to
  reflect the launch issue closing without a fix.
- `README.md` version line bumped 1.1.1 → 1.2.0 (missed in the
  1.2.0-alpha release commit).
- Internal cleanup from a 3-agent code-review pass: extracted
  `MakeBeadFiller` helper to dedupe the sphere / scaled-ellipsoid
  branch in the Preview Clay Model loop; inlined a read-once
  `radius` local; stripped 19 narrative "Slice 2X / 5X" tags
  from production comments (slice mapping is preserved by git
  history, the changelog, and the architecture doc); consolidated
  5 inline copies of the "no parent → centered on screen"
  comment into a single explanation in the `CenterOnActiveScreen`
  docstring.

## [1.2.0-alpha] — 2026-05-03

Settings UI redesign + Material section expansion + build-volume
safety + automatic regeneration. Largest user-visible release since
1.0; everything below was developed on the `settings-ui` branch
across slices 1, 2a–2f, 3, and 5a–5c.

### Added

- **Landscape Settings dialog**. Reorganised from a tall single-
  column scroll into a 3-column layout (Clay Material + Build
  Volume / Tool + Nozzle + Toolpath / Robot + Extruder). Same
  fields, less scrolling, sections match how the parameters
  conceptually relate.
- **Water % added** (Material section). Records the lab's mix
  recipe — additive % of dry clay mass (6% = 60 g water per 1 kg
  dry, standard pottery convention). Recorded only for now;
  downstream behaviour (nozzle / feedrate recommendations) wired
  in a later release once the lab's 6/8/10/12% experiments
  produce a defensible curve.
- **Shrinkage compensation** (Material section). Toggle + total
  drying-plus-firing %, range 0–25. When enabled, the slice
  pipeline scales input geometry uniformly (X = Y = Z) about
  the part footprint centroid on Z = 0 by 1 / (1 − pct/100), so
  the printed and later shrunk part lands at the modeled size.
  Source Rhino object stays at design size; only the in-memory
  copy used by the slicer grows. Status line shows the applied
  scale (e.g. *"scaled +13.6% for 12.0% shrinkage compensation"*).
- **Build-volume safety**. Two checks added to the slice path:
  pre-slice on the post-translate, post-shrinkage geometry bbox
  (cancellable popup) and post-slice on the full skirt + base +
  part frame stream (informational popup). When the toolpath
  exceeds the configured build volume, **Send to RoboDK is
  hard-blocked** until you re-slice with the issue resolved
  (move part, shrink build volume, lower shrinkage %).
- **Automatic regeneration on settings change**. Closing the
  Settings dialog re-runs the full slice pipeline against the
  same geometry — no need to click Slice after tweaking shrinkage,
  layer height, base count, etc. Layer + Outer Wall Bracing combo
  is the only exception (it prompts mid-slice for flip + offset
  distance); that case still asks you to click Slice.
- **Automatic regeneration on geometry change**. Transforming the
  source object in Rhino (move, scale, rotate, gumball drag) re-
  runs the slice pipeline automatically, debounced 500 ms so a
  continuous drag coalesces into one rebuild on release.
- **Skirt and Base in Preview Clay Model**. The clay preview now
  pipes the skirt and base layers along with the part body, so
  what you see is the full clay deposition the robot will lay
  down — not just the part.
- **Elliptical pipe in Preview Clay Model**. When layer height is
  less than bead diameter, the bead is squashed vertically and
  spreads laterally; the preview now reflects this with an area-
  conserved ellipse (W = D² / H, vertical axis = H). With
  D = 2.5 mm and H = 1.8 mm, the piped bead becomes 3.47 × 1.8 mm.
  When H = D the cross-section stays circular.
- **`ARCHITECTURE.md`** at the repo root — eight Mermaid diagrams
  + tables documenting folder map, panel buttons, slice pipeline,
  send-to-RoboDK pipeline, settings flow, cached panel state,
  "where to look when fixing X", and recent slice history.

### Changed

- **Build Volume schema simplified**. Five fields
  (XMin/XMax/YMin/YMax/Height) collapsed to three (Width/Depth/
  Height). The volume is now always centered on the world origin
  in XY (build plate at world 0,0,0), matching what auto-translate
  targets and how commercial slicers (PrusaSlicer, Cura) present
  bed dimensions. Pre-1.2 settings.json files migrate
  automatically on first load — Width = old XMax − XMin, Depth =
  old YMax − YMin — and write the new schema on next Save. The
  pipeline still has access to XMin/XMax/YMin/YMax via computed
  read-only properties, so no downstream code needed editing.
- **"Robot / Printer" → "Robot / Extruder"** in the Settings
  dialog. Reflects what the section actually configures.
- **Nozzle dropdown moved out of Robot section** into its own
  "Tool / Nozzle" group. Placeholder for the planned nozzle-
  parameter expansion (#12).
- **All panel-originated popups now centered on the active
  screen**. Previously anchored to the docked panel — when the
  panel was narrow or on a screen edge, popups (build-volume
  warning, Send-blocked, Outer Wall Bracing rejection,
  Replace-RoboDK-session, RoboDK-stale, Preview Clay Model,
  Settings dialog itself) clipped at the corner. Now they appear
  mid-screen on whichever monitor your cursor is on.

### Fixed

- **Layer height > bead diameter** is now rejected with an
  explanatory popup at slice time. Previously the slice ran and
  produced toolpath that the extruder physically can't deposit
  (the bead can't span a vertical gap larger than its own
  diameter). Same gate fires on auto-regenerate paths.

## [1.1.1-alpha] — 2026-04-25

Polish release rolling up issues #1, #2, #4, #5, #6, #7, #8, #9
plus a critical Outer Wall Bracing fix and several side-of-mouth
quality-of-life additions. Issue #3 (Deconstruct) is the only
original-list item still pending and will land in a later release.

### Added

- **Skirt** (Issue #8). Every part now starts with a 15 mm outward
  skirt loop printed before the part itself — primes the extruder and
  gives a visible alignment reference. Always-on (no setting), single
  closed loop derived from the lowest contour. Visualized in Rhino on
  the `3DP::Skirt` layer (blue) and concatenated in front of the part
  toolpath in the curve sent to RoboDK, so the robot prints
  *skirt → part* with one approach at the start and one retract at the
  end (no Z lift between the two).
- **Build Volume preview** (companion to Issue #8). A dark-cyan
  wireframe box visualizes the cell's printable space at slice time,
  on layer `3DP::Build Volume`. Bounds are user-editable in Settings
  (X min/max, Y min/max, Z height — Z always starts at the build
  plate). Defaults match CCL-ALTAR-01: −200 to 200 mm in X and Y,
  1000 mm tall.
- **Print Position marker** (Issue #1). A small RGB axis cross at
  world origin marks where the print physically lands, on layer
  `3DP::Print Position`.
- **Auto-translate to origin** (Issue #1). Selecting a Brep/Mesh and
  clicking Slice now physically moves the source object so the bbox
  bottom-center sits on world origin — the commercial-slicer
  convention. Move is undoable with `Ctrl+Z`. Subsequent slices on
  the same object are no-ops. Status messages report the distance
  moved (e.g. *"Geometry translated 31.8 mm to origin for printing"*).
- **Import / Export Settings file** (Issue #9). Settings dialog
  gains `Import…` and `Export…` buttons. Export writes the current
  dialog values to a JSON file without touching the global config;
  Import loads a JSON into the dialog (pending until OK). Lets users
  share / version-control their tuned configurations.
- **Bundled CCL RoboDK app config** (Issue #4). The repo now ships
  `robodk_station/settings.ini` and `robodk_station/layout6.0.1.ini`
  alongside the `.rdk` station. Copying these into `%APPDATA%\RoboDK\`
  matches the lab's RoboDK UI layout, enables `AUTO_FIT_NEW=false`
  (so saved views in the station persist across reopens), and uses
  the same panel/dock arrangement we work with at CCL. README has
  install instructions.
- **PBR clay material per preset** (Issue #5 / #6). Preview Clay
  Model now applies a physically-based render material to the
  `3DP::Clay Model` layer that matches the selected clay preset
  (Porcelain / Stoneware / Earthenware) — including correct
  Roughness and Subsurface for Porcelain. Renders properly in Rhino
  8's Rendered viewport.
- **Spiral follows curve normal** (Toolpath group). Optional banking
  of the build plate to follow the surface normal of the part during
  Spiral mode. Off by default; comes with a custom warning dialog
  when enabled.
- **RoboDK out-of-sync warnings**. When a settings change clears the
  Rhino toolpath but RoboDK still holds the previous send, a
  yellow-icon "RoboDK out of sync" modal fires so the user doesn't
  accidentally simulate stale program state.
- **Outer Wall Bracing — ruled-geometry gate**. Bracing now refuses
  to run on free-form / organic geometry (sphere, sweep, organic
  Brep) with a clear modal directing the user to either disable
  bracing or pick an extruded / ruled-surface part (cylinder, prism,
  cone, planar extrusion). The per-layer DivideByCount + seam-align
  algorithm only behaves on ruled geometry; on free-form shapes the
  seam wanders between layers and the bracing twists. Mesh inputs
  are accepted (no NURBS degree to test, trust the user).

### Changed

- **"Inner Wall Bracing" renamed to "Outer Wall Bracing"** (Issue
  #7). Reinterpreted: the slice contour is *always* the outer wall
  regardless of flip direction. Inner toolpath is no longer baked
  and no longer printed — the inner curve only exists as the
  bracing's inward anchor. Settings checkbox label and `HelixParameters`
  field renamed accordingly.
- **Settings dialog scrollable** (Issue #2). Settings groups now
  live in a scrollable container so smaller laptop displays don't
  push the OK / Cancel row off-screen. Trimmed redundant fields
  (Height offset bottom/top, Travel speed, Ribbon width); retired
  the ribbon-mesh visualization entirely.
- **Settings dialog adds Build Volume group**. Five fields for the
  cell envelope (X min, X max, Y min, Y max, Z height). Editable,
  exported / imported via the Settings file plumbing.
- **No auto-launch of RoboDK on settings change**. RoboDK no longer
  launches or re-sends automatically when the user changes settings
  — that is now reserved for explicit `Send to RoboDK` (and
  `Run All`) clicks. The settings-change handler still re-bakes the
  Build Volume box and Print Position marker so the visual stays
  fresh, and warns if the previous RoboDK send is now stale.
- **`Pipes` button renamed to `Preview Clay Model`** (Issue #5).
  Clarifies the button's actual function. Sphere stride was added
  to bound mesh density on long polylines.

### Fixed

- **Outer Wall Bracing on free-form geometry** (parked critical
  issue closed by the gate above). Previously, bracing on organic
  shapes produced a twisted unprintable structure; now those inputs
  are rejected up front instead of silently producing junk.
- **RoboDK Curve Follow binding** ("Path points: 0", "Invalid
  input" popup, red-X icon). Caused by `setMachiningParameters`
  being called with the `'No_Update'` flag — that mode generated
  valid programs but never registered the UI binding. Now the
  Machining + ProgEvents `setParam` calls run *first*, then
  `setMachiningParameters` is called *without* `'No_Update'`,
  binding the curve into the project's UI dropdown and triggering
  the path solve in one step.
- **Tolerant template lookup**. If the saved `.rdk` station is in a
  renamed-template state (because the user accidentally hit Save in
  RoboDK after a previous run), the script now finds the template
  by project-name prefix instead of crashing with `RuntimeError:
  3DP_Template machining project not found`.
- **Stale-cleanup that doesn't nuke its own template**. When the
  saved-state's renamed name happens to equal the new run's
  computed name, the old cleanup path would delete the chosen
  template. Now compares by RoboDK's internal `.item` handle and
  skips the template itself.
- **Build Volume box and Print Position marker survive settings
  changes**. Previously wiped by `ClearGeneratedContent` and never
  re-baked until the next manual Slice; now the settings handler
  re-bakes both regardless of slice mode.
- **Geometry origin translation no longer destroys companion
  geometry references**. Translates the actual selected object
  (commercial-slicer convention) rather than translating a hidden
  copy, removing the previous "where did my model go?" surprise.
- **`.gitignore` tidy** baseline (commit 5d2d2fa, on `main`).

### Removed

- **`3DP::Ribbon` layer** and the ribbon-mesh visualization. The
  feature was never used and complicated the Settings dialog.
- **`3DP::Inner Toolpath` layer** in Outer Wall Bracing mode. The
  inner curve still computes (as the bracing's inward anchor) but
  is no longer baked or printed.
- **Travel speed UI field, Height offset bottom/top fields, Ribbon
  width field** from the Settings dialog (Issue #2 trim).

### Migration notes

- Users on **v1.1.0-alpha**: no action needed for plugin
  installation; just rebuild and reload. Persisted settings will be
  read; new fields (Build Volume) come from defaults on first load.
- If you'd previously hit `Save` in RoboDK on the loaded station,
  your `.rdk` may carry a renamed `3DP_Template`. The plugin now
  handles this transparently, but to clean up: open the `.rdk`,
  rename any `3DP_<...>` machining project back to `3DP_Template`,
  delete generated programs, and resave.

[1.3.0-alpha]: https://github.com/CyberCraftLab/CCL_Clay3DP/releases/tag/v1.3.0-alpha
[1.2.1-alpha]: https://github.com/CyberCraftLab/CCL_Clay3DP/releases/tag/v1.2.1-alpha
[1.2.0-alpha]: https://github.com/CyberCraftLab/CCL_Clay3DP/releases/tag/v1.2.0-alpha
[1.1.1-alpha]: https://github.com/CyberCraftLab/CCL_Clay3DP/releases/tag/v1.1.1-alpha

---

## [1.1.0-alpha] — earlier

Initial alpha tag rolled out before the polish branch. Carried the
Spiral / Layer slice modes, the Stoneflower-tuned printability
analyzer, the RoboDK Send pipeline (single curve, single approach +
retract), and the original Inner Wall Bracing scaffolding (since
renamed to Outer Wall Bracing). See branch history for details.
