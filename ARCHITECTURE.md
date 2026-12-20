# CCL_Clay3DP — Architecture overview

Last refreshed 2026-12-20 for `main` after `v1.3.0-alpha`: ready-to-use panel, saved preset and mode changes, Run all summary, live Settings checks, outdated-toolpath block, and RoboDK's answer in the panel. The CHANGELOG lists these under *Unreleased*.

This document is meant to be printed and pinned next to the workstation. Each diagram is a Mermaid block — render in VS Code (Mermaid extension), GitHub, or paste into <https://mermaid.live> to view/export PNG.

---

## 1. Folder map

```
CCL_Clay3DP/
├── CCL_Clay3DPPluginInfo.cs       # Plugin class + assembly metadata (GUID, version comes from the csproj)
├── Commands/
│   ├── CCL_Clay3DPCommand.cs      # `CCL_Clay3DP` — shows the dock panel
│   └── CciGalleryCommand.cs       # `CciGallery` — preview window for every Cci control
├── UI/
│   ├── CCL_Clay3DPPanel.cs        # The dockable panel — layout + the workflow handlers (RunPipeline etc.)
│   ├── BuildVolumeDialog.cs       # Build-volume pop-ups + CenterOnActiveScreen for every popup
│   ├── PrintSummaryDialog.cs      # Run all's last step: summary, then Send or Close
│   ├── CciTheme.cs                # CCI design tokens: colours, fonts (cached), spacing, hairline pens
│   ├── PluginIcon.cs              # Embedded CyberCraft logo: panel/tab icon + header image
│   └── Controls/                  # Custom-drawn Eto Drawables (no stock controls in the panel)
│       ├── CciDraw.cs             # Text measuring + manual letter-spacing helpers
│       ├── CciButton.cs, CciSegmented.cs, CciCard.cs
│       ├── CciBadge.cs            # incl. ForPluginVersion() — badge text from the assembly version
│       ├── CciRailNode.cs         # 01/02/03 workflow-rail node (Idle / Active / Done / Locked)
│       ├── CciConsole.cs          # Status log that replaced the status/detail labels
│       └── CciToggle.cs, CciStepper.cs, CciProgress.cs   # Ready for Settings dialog; gallery-only so far
├── Settings/
│   ├── SettingsDialog.cs          # Modal dialog with Material / Tool / Toolpath / Robot / Build Volume
│   └── SettingsManager.cs         # JSON load/save (settings.json); also Import/Export to user file
├── Models/                         # Pure data classes — no behavior, no dependencies on other layers
│   ├── PipelineSettings.cs        # Root settings record (composes the others)
│   ├── ClayMaterialSettings.cs    # Bead diameter, max overhang, density, water %, shrinkage comp
│   ├── BaseSettings.cs            # Multi-layer raft (Issue #10)
│   ├── RobotSettings.cs           # Feed rate, spindle, nozzle, RoboDK paths
│   ├── Parameters.cs              # GeometrySelection, BuildVolumeSettings, HelixParameters, HeightParameters
│   ├── ClayBeadGeometry.cs        # Bead-width helper (W = D²/H); shared by viz + bracing kiss offset
│   ├── ClayPresets.cs             # Porcelain / Stoneware / Earthenware presets
│   └── ClayPreviewMaterials.cs    # PBR material per preset for Preview Clay Model
├── Core/                           # Geometry pipeline primitives
│   ├── GeometrySelector.cs        # Rhino object picker (Brep/Surface/Mesh)
│   ├── GeometryCurvature.cs       # IsRuled() — bracing-compatibility check
│   ├── ContourSlicer.cs           # Brep/Mesh → planar contour curves at layer Z's
│   ├── SpiralInterpolator.cs      # Contours → spiral points at FrameSpacingMm (arc length, shared-centroid seams)
│   ├── FrameComputer.cs           # Toolpath points → robot Plane frames (with normals)
│   ├── SkirtBuilder.cs            # Bottom contour + offset → skirt curve + frames
│   ├── BaseBuilder.cs             # Multi-layer raft under the part (Issue #10)
│   ├── InfillGenerator.cs         # ±45° cross-hatch infill for base layers
│   ├── LayerToolpath.cs           # Layer mode: curve → spaced points → frames
│   ├── FlatFrames.cs              # +Z frames along skirt / base curves
│   ├── SeamAlignment.cs           # Same start point on every layer
│   └── SpiralResult.cs            # The cached output of one slice (both modes)
├── Analysis/
│   ├── AnalysisChannel.cs         # Clay / Robot / Combined
│   ├── HeatmapDisplay.cs          # Scores mesh vertices (overhang, wrist velocity), colours the mesh, reports the share that is too steep
│   ├── PrintSummary.cs            # Size, layers, toolpath length, print time and warnings for Run all
│   └── BuildVolumeCheck.cs        # Slice 2d — bbox vs build volume overflow detection
├── Baking/                         # Everything that writes to the Rhino document
│   ├── GeneratedLayers.cs         # The `3DP::` layer names; create, find, clear
│   ├── ToolpathBaker.cs           # Toolpaths, skirt, base, bracing, markers, build volume
│   └── ClayPreview.cs             # Preview clay: bead tubes + clay render material
├── RoboDK/
│   ├── FrameSerializer.cs         # SpiralResult.Frames → JSON for the Python script
│   ├── RoboDKSubprocess.cs        # Runs the Python script via cmd.exe; Python connects to RoboDK
│   └── SendResult.cs              # Reads the result line from the script's log
└── Zigzag/                         # Outer Wall Bracing (Layer Slice mode)
    └── ZigzagGenerator.cs          # Triangle-wave + cosine-wave bracing generators
                                    # (BuildSingleContour, BuildSinusoidalSingleContour)

PostProcessor/                      # Outside the plugin project; copied into RoboDK's Posts\ folder
└── KUKA_CNC_2_1_ISG_CCL_3DP_WIP_MS_S_INT_HSC_WAIT_S_DELAY.py   # KUKA CNC ISG post (see section 4a)
```

**Dependency direction (lower depends on higher, never the reverse):**

```mermaid
graph TD
    Commands[Commands/]
    UI[UI/CCL_Clay3DPPanel + UI/Controls]
    SettingsLayer[Settings/]
    AnalysisLayer[Analysis/]
    RoboDKLayer[RoboDK/]
    CoreLayer[Core/]
    ZigzagLayer[Zigzag/]
    BakingLayer[Baking/]
    ModelsLayer[Models/]

    Commands --> UI
    UI --> SettingsLayer
    UI --> AnalysisLayer
    UI --> RoboDKLayer
    UI --> CoreLayer
    UI --> BakingLayer
    UI --> ZigzagLayer
    UI --> ModelsLayer

    SettingsLayer --> ModelsLayer
    SettingsLayer --> UI
    BakingLayer --> CoreLayer
    BakingLayer --> ZigzagLayer
    BakingLayer --> ModelsLayer
    AnalysisLayer --> BakingLayer
    AnalysisLayer --> CoreLayer
    AnalysisLayer --> ModelsLayer
    RoboDKLayer --> ModelsLayer
    CoreLayer --> ModelsLayer
    ZigzagLayer --> CoreLayer
    ZigzagLayer --> ModelsLayer
```

**Models has no dependencies** — it's the leaf. The one two-way link is UI ↔ Settings: the panel opens the dialog, and the dialog takes its logo from `UI/PluginIcon`. Anything else circular is a bug.

---

## 2. The panel — every user-visible control

Since v1.3.0-alpha the panel is the CCI "Workflow Rail" layout, built by `BuildUI` from `Cci*` controls inside a vertical `Scrollable`. Top to bottom:

| Area | Built by | Control | Wired to |
|---|---|---|---|
| Header | `BuildHeader` | logo, `CciBadge.ForPluginVersion()`, **Settings** `CciButton` | `OnSettingsClick` |
| Material card | `BuildMaterialCard` | `CciCard` with preset name + bead/overhang/shrink line | `RefreshMaterialCard` |
| Preset chips | `BuildUI` | `CciSegmented` (Chips) Porcelain / Stoneware / Earthenware | `ApplyPreset` (preset-derived fields only) |
| Mode switch | `BuildUI` | `CciSegmented` (Solid) Spiral slice / Layer slice | sets `Helix.SpiralSlice` |
| 01 Slice | `BuildRail` | `CciRailNode` + **Pick geometry & slice** | `OnSliceClick` |
| 02 Analyze | `BuildRail` | `CciRailNode` + Clay/Robot/Both `CciSegmented` + **Analyze printability** | `OnAnalyzeClick` |
| 03 Send | `BuildRail` | `CciRailNode` + **Send to RoboDK** | `OnSendToRoboDKClick` |
| Secondary | `BuildSecondary` | **Run all**, **Preview clay** | `OnRunAllClick`, `OnPreviewClayModelClick` |
| Console | `BuildUI` | `CciConsole` (5 visible lines) | fed by `SetStatus` / `SetDetail` |

The chips and mode switch go through `SaveAndRegenerate`: save to `settings.json`, then `RegenerateAfterSettingsChange`, the same re-slice as after Settings OK. `ApplyPreset` asks first (`ConfirmReplaceEditedClay`) when the current clay values were edited. `RefreshFromSettings` syncs the controls with `_settings`, using `SetSelectedQuiet` so no handlers fire.

```mermaid
flowchart TD
    Settings([Settings button]) --> OnSettingsClick
    Slice([01 Pick geometry & slice]) --> OnSliceClick
    Analyze([02 Analyze printability]) --> OnAnalyzeClick
    Send([03 Send to RoboDK]) --> OnSendToRoboDKClick
    RunAll([Run all]) --> OnRunAllClick
    Preview([Preview clay]) --> OnPreviewClayModelClick
    Chips([Preset chips]) --> ApplyPreset
    Mode([Spiral / Layer switch]) --> SetMode[Helix.SpiralSlice]

    OnSettingsClick --> SettingsDialog
    SettingsDialog -->|user clicks OK| AutoRebuildPath
    AutoRebuildPath["Auto-rebuild path<br/>(Slice 2e: calls RunPipeline<br/>except Layer+Bracing)"]

    OnSliceClick --> SlicePipeline[Slice pipeline<br/>see section 3]
    OnAnalyzeClick --> HeatmapDisplay
    OnSendToRoboDKClick --> SendPipeline[Send pipeline<br/>see section 4]
    OnRunAllClick -->|chains| OnSliceClick
    OnRunAllClick -->|only if the picked part was sliced| OnAnalyzeClick
    OnRunAllClick -->|then| PrintSummaryDialog
    PrintSummaryDialog -->|user clicks Send| OnSendToRoboDKClick
    OnSendToRoboDKClick -.->|RoboDK has answered| OnSendFinished

    OnPreviewClayModelClick --> PreviewBuild[Build mesh tube around toolpath<br/>at bead diameter]
```

**Key gates that block buttons / pipeline runs:**

- `_unlocked` — true from the start when the saved settings are usable. With no saved settings, unreadable ones, or a layer height above the bead, the 01/02/03 buttons, analysis channel, Run all, Preview clay, preset chips and mode switch stay disabled until Settings is saved. `ApplyLockState` also drives the rail nodes: all **Locked** (dimmed) while locked; otherwise 01 **Active**, 02/03 **Idle**. A successful slice or analysis marks its node **Done** (and a slice activates 02). 03 is **Active** while RoboDK works and **Done** only when the program is ready (`OnSendFinished`). Cci controls don't repaint on their own when `Enabled` flips, so `ApplyLockState` invalidates them.
- `_slicing` — while a slice runs or waits for an answer in the command line, Settings, the chips, the mode switch and a second slice are refused (`RefuseWhileSlicing`). A geometry-change rebuild waits until it is done.
- `_lastSliceOutOfBounds` — set by post-slice build-volume check (Slice 2d; more than 0.01 mm outside counts). When true, Send shows a "robot would crash" popup and refuses to run. RunAll stops before Analyze, the summary and Send.
- **Outdated toolpath** — Send refuses when `_partChangedSinceSlice` is set or `SlicingSettingsKey(_settings)` differs from `_lastSliceSettingsKey`. Speeds and nozzle are not part of the key; they are applied when sending.
- **Layer height ≤ bead diameter** (Slice 5a) — checked at the top of RunPipeline (and again at the top of OnPreviewClayModelClick). Layer height larger than bead diameter is physically impossible (clay can't span a vertical gap larger than itself); rejected with an explanatory popup before any state changes. Settings checks the same rule (`PipelineSettings.LayerExceedsBead`) while the user types and disables OK.
- **Outer Wall Bracing requires ruled geometry** — checked inside RunPipeline. Layer mode + bracing on free-form geometry is rejected before any state changes.

---

## 3. Slice pipeline (RunPipeline)

`RunPipeline(GeometrySelection)` is the single entry point — three call sites feed into it. Don't sneak slice logic into a single caller; modify RunPipeline so all three paths get it.

```mermaid
flowchart TD
    SliceClick[OnSliceClick<br/>manual] --> Pick[GeometrySelector.Select<br/>Brep/Surface/Mesh]
    Pick -->|null| Cancel1([cancelled])
    Pick --> RunPipelineIn

    SettingsAuto[Settings OK, preset or mode<br/>auto-rebuild — Slice 2e] --> LBCheck1{Layer + Bracing?}
    LBCheck1 -->|yes| Fallback1([clear + 'click Slice'<br/>fallback message])
    LBCheck1 -->|no| RunPipelineIn2[RunPipeline _lastRawGeometry]

    GeomChange[OnRhinoObjectReplaced<br/>Slice 2f] --> Match{ObjectId match<br/>_lastRawGeometry?<br/>+ not suppressed}
    Match -->|no| Ignore([ignore])
    Match -->|yes| Debounce[UITimer 500 ms<br/>coalesces drag]
    Debounce --> Elapsed[OnRebuildDebounceElapsed]
    Elapsed --> LBCheck2{Layer + Bracing?}
    LBCheck2 -->|yes| Fallback2([click Slice fallback])
    LBCheck2 -->|no| Fetch[doc.Objects.Find<br/>build fresh GeometrySelection]
    Fetch --> RunPipelineIn3[RunPipeline fresh]

    RunPipelineIn[RunPipeline] --> LayerHeightGate{LayerHeight > BeadDiameter?<br/>Slice 5a}
    RunPipelineIn2 --> LayerHeightGate
    RunPipelineIn3 --> LayerHeightGate
    LayerHeightGate -->|yes| RejectLayer([popup: physically impossible])
    LayerHeightGate -->|no| BracingGate{Layer + Bracing<br/>on free-form?}
    BracingGate -->|yes| RejectBracing([popup: bracing not permitted])
    BracingGate -->|no| Reset[_lastSliceOutOfBounds = false]

    Reset --> Clear[GeneratedLayers.ClearAll<br/>_lastResult = null]
    Clear --> Translate[Auto-translate to origin<br/>doc.Objects.Transform inside<br/>_suppressGeometryChangeRebuild guard]
    Translate --> CacheRaw[_lastRawGeometry =<br/>post-translate selection]
    CacheRaw --> Shrink{Shrinkage enabled?}
    Shrink -->|yes| ApplyScale[Transform.Scale about Point3d.Origin<br/>factor = 1 / 1−pct/100]
    Shrink -->|no| Bake
    ApplyScale --> Bake[ToolpathBaker:<br/>print-position marker + build volume]
    Bake --> Status[SetStatus: translation + scale note]
    Status --> PreCheck[BuildVolumeCheck pre-slice<br/>geometry bbox]
    PreCheck -->|HasOverflow| PrePopup{BuildVolumeDialog.ConfirmSlice}
    PrePopup -->|Cancel| Cancel2([slice cancelled])
    PrePopup -->|Continue Anyway| ModeChoice
    PreCheck -->|fits| ModeChoice
    ModeChoice{Spiral or Layer mode?}
    ModeChoice -->|Spiral| RunSliceAndBake[RunSliceAndBake<br/>see section 3a]
    ModeChoice -->|Layer| RunLayerSlice[RunLayerSlice]
    RunSliceAndBake --> PostCheck
    RunLayerSlice --> PostCheck
    PostCheck[BuildVolumeCheck post-slice<br/>FrameStreamBoundingBox<br/>skirt + base + part frames]
    PostCheck -->|HasOverflow| ArmFlag[_lastSliceOutOfBounds = true<br/>BuildVolumeDialog.NotifySendBlocked]
    PostCheck -->|fits| Done([slice complete])
    ArmFlag --> Done2([baked but Send blocked])
```

### 3a. Spiral runner — RunSliceAndBake

```mermaid
flowchart TD
    Start[RunSliceAndBake input:<br/>scaled GeometrySelection]
    Start --> Base{Base enabled?<br/>BaseSettings.EnableBase}
    Base -->|yes| BuildBase[BaseBuilder.BuildUnder<br/>part copy raised<br/>by N x LayerHeight]
    Base -->|no| Working[working = original]
    BuildBase --> Working
    Working --> SliceContours[ContourSlicer.Slice<br/>at layer Z's]
    SliceContours --> Spiral[SpiralInterpolator.Interpolate<br/>re-slice at 0.5 mm, walk by arc length<br/>at FrameSpacingMm, pitch = LayerHeight]
    Spiral --> Frames[FrameComputer.ComputeFrames<br/>points + outward surface normal]
    Frames --> SpiralCurve[SpiralInterpolator.CreateSpiralCurve]
    SpiralCurve --> Store[Store SpiralResult:<br/>ToolpathPoints, Frames, SpiralCurve, Contours]
    Store --> BakeCurve[ToolpathBaker.BakeSpiral<br/>'3DP::Spiral Toolpath']
    BakeCurve --> Skirt[FinishSlice: skirt + base<br/>attached and baked, both modes]
    Skirt --> Done([_lastResult populated])
```

**Spiral sampling (Issue #22).** `Interpolate` re-slices the brep/mesh internally at 0.5 mm (independent of print layer height), walks each contour by arc length, and aligns seams to a **shared centroid** (`ComputeSharedCentroid`, mean of all layer centroids) so parameter 0 sits in the same angular column on every layer. Each sample is projected onto the surface only when the closest surface point is within LayerHeight/2 in Z: steep walls are hugged, near-flat regions fall back to the chord to keep Z monotonic. Skirt and base contours derive their sample count from perimeter ÷ `FrameSpacingMm`.

`RunLayerSlice` is similar but produces per-layer closed loops instead of a continuous spiral, resampled with `DivideByLength` at `FrameSpacingMm` (base infill keeps vertex sampling so U-turn corners stay exact). With Outer Wall Bracing on, it also builds a bracing rib per layer via `Zigzag/`:

- `BracingContactPoints` (4–500) sets how often the rib touches the wall, independent of frame spacing; the generator samples 2× internally so the pattern closes regardless of parity.
- `SinusoidalBracing` picks `BuildSinusoidalSingleContour` (cosine wave) over `BuildSingleContour` (triangle wave).
- Both shift the whole pattern inboard by `wallOffset = W/2` (`ClayBeadGeometry.ComputeWidth`), so the bracing bead overlaps the wall bead by half a bead width ("french kiss").
- The sinusoidal generator also takes the shared centroid as its seam target, so wave peaks stack vertically across layers; the triangle-wave generator does not.

---

## 4. Send-to-RoboDK pipeline

```mermaid
flowchart TD
    Send[OnSendToRoboDKClick]
    Send --> OOB{_lastSliceOutOfBounds?}
    OOB -->|yes| Block([popup: robot would crash<br/>Send refused])
    OOB -->|no| Stale{part or slicing settings<br/>changed since the slice?}
    Stale -->|yes| BlockStale([popup: slice again<br/>Send refused])
    Stale -->|no| RunningCheck{IsRoboDKRunning?<br/>Process.GetProcessesByName}
    RunningCheck -->|yes| Confirm{ConfirmReplaceRoboDKSession<br/>YesNo popup}
    Confirm -->|No| Cancelled([cancelled])
    Confirm -->|Yes| Perform
    RunningCheck -->|no| Perform
    Perform[PerformSendToRoboDK]
    Perform --> Combine[Combine SkirtFrames + BaseFrames + Frames<br/>into one continuous stream]
    Combine --> Serialize[FrameSerializer.SerializeToFile<br/>writes JSON to temp file]
    Serialize --> Subprocess[RoboDKSubprocess.SendFrames]
    Subprocess --> WriteScript[Generate Python script with<br/>JSON path + RoboDK paths from settings]
    WriteScript --> Cmd[Process.Start cmd.exe<br/>cmd /c python script  log]
    Cmd --> Python[Python: connects to RoboDK via Robolink<br/>auto-launches RoboDK if not running]
    Python --> LoadStation[setParam Unsaved=0<br/>CloseStation<br/>AddFile station_template.rdk]
    LoadStation --> AddCurve[AddCurve<br/>combined skirt+spiral curve]
    AddCurve --> Bind[Find 3DP_Template machining item<br/>setMachiningParameters with curve]
    Bind --> Result[Script writes a RESULT line to its log]
    Cmd --> Wait5s[C# waits up to 5 s<br/>then Rhino is usable again]
    Result -.-> Poll[Background task finds the RESULT line]
    Poll --> Answer([OnSendFinished: program ready,<br/>incomplete, none, or transfer failed])
```

**RoboDK's answer:** `setMachiningParameters` returns 1.0 when the robot can follow the whole path and a negative number when it can't (measured with RoboDK 6: -2 when part of the path is out of reach, -5 when the start is). With -2 RoboDK still creates a program, which is valid by itself but stops partway, so the status decides, not `prog.Valid()`. The log is polled because a script that had to start RoboDK keeps running until RoboDK is closed.

### 4a. Post processor (in RoboDK, after the plugin hands off)

RoboDK turns the curve-follow project into G-code with `PostProcessor/KUKA_CNC_2_1_ISG_CCL_3DP_WIP_MS_S_INT_HSC_WAIT_S_DELAY.py`, which must be copied into RoboDK's `Posts\` folder. CCL-specific behaviour, all in that file:

- **HSC smoothing:** MoveL sections are wrapped in `#HSC ON [BSPLINE PATH_DEV 0.2000 TRACK_DEV 5.0000]` and closed with `#HSC OFF` before any MCS transition (avoids KUKA CNC error 120102).
- **Extruder-off lead:** `S1` is moved `EXTRUDER_OFF_DELAY_S` earlier so flow stops at the intended end point.
- **Retract lookahead (v1.3.0):** on a retract, `S1` moves `RETRACT_LOOKAHEAD_POINTS` (10) MoveL points earlier and the last active `S` is re-issued before the first print point after the plunge. Retracts are detected by a MoveL feed-rate jump > `RETRACT_SPEED_RATIO` (1.3×), because RoboDK's CNC import turns `G0` into fast MoveL; MoveJ is a fallback trigger.
- **Rapids:** MoveJ is emitted as `G01` at `RAPID_FEED_MM_MIN` (F3000) rather than `G00`; tool change `T<N> M6` comes from the reference-frame name (T10/T11/T12).

**Cold start:** `Robolink()` starts RoboDK if it isn't running. If the panel stays on "RoboDK is building the program…", the script is still running or waiting, usually for a RoboDK dialog. `%TEMP%/ccl_clay3dp_TIMESTAMP.log` (path printed on each send) shows the last step it reached.

---

## 5. Settings flow

```mermaid
flowchart LR
    Disk[(settings.json<br/>%APPDATA%/McNeel/Rhinoceros/8.0/Plug-ins/CCL_Clay3DP)]
    Manager[SettingsManager.Load / Save]
    Live[_settings in panel<br/>PipelineSettings instance]
    Dialog[SettingsDialog<br/>landscape 3-col layout]
    UserFile[(User-chosen JSON file)]

    Disk -->|Load on panel ctor| Manager
    Manager --> Live
    Live -->|a copy, so Cancel discards edits| Dialog
    Dialog -->|OK| ApplyDialogToSettings[ApplyDialogToSettings<br/>writes every field back]
    ApplyDialogToSettings --> Manager
    Manager --> Disk

    Dialog -->|Import button| UserFile
    UserFile -->|SettingsManager.LoadFrom| Dialog
    Dialog -->|Export button| UserFile2[(User-chosen JSON file)]
```

If `settings.json` can't be read, `Load` returns defaults and sets `LoadProblem`; the panel tells the user, and the next `Save` first moves the old file to `settings.unreadable-<date>.json`.

`SettingsDialog.CheckValues` runs on every change of a checked field and after loading or importing. It shows notes below the fields; only values that can't be sliced disable OK.

### PipelineSettings composition

```mermaid
classDiagram
    class PipelineSettings {
        ClayMaterialSettings Clay
        HelixParameters Helix
        RobotSettings Robot
        BaseSettings Base
        HeightParameters Height
        BuildVolumeSettings BuildVolume
    }
    class ClayMaterialSettings {
        string PresetName
        double BeadDiameter
        double MaxOverhangAngle
        double MaterialDensity
        double WaterPercent
        bool EnableShrinkageCompensation
        double ShrinkagePercent
    }
    class HelixParameters {
        double LayerHeight
        bool DirectionCCW
        double FrameSpacingMm
        bool SpiralSlice
        bool OuterWallBracing
        int BracingContactPoints
        bool SinusoidalBracing
        bool SpiralFollowsCurveNormal
        double StartAngle
    }
    class RobotSettings {
        double FeedRate
        double TravelSpeed
        double MaxWristAngularVelocity
        double SpindleSpeed
        string NozzleTool
        string RoboDKExecutablePath
        string RoboDKStationTemplatePath
        string RoboDKProjectName
    }
    class BaseSettings {
        bool EnableBase
        int LayerCount
    }
    class BuildVolumeSettings {
        double Width
        double Depth
        double Height
        +XMin XMax YMin YMax computed JsonIgnore
    }
    PipelineSettings --> ClayMaterialSettings
    PipelineSettings --> HelixParameters
    PipelineSettings --> RobotSettings
    PipelineSettings --> BaseSettings
    PipelineSettings --> BuildVolumeSettings
```

---

## 6. Cached state in the panel — fields that span method calls

| Field | Type | Set by | Read by | Purpose |
|---|---|---|---|---|
| `_settings` | `PipelineSettings` | ctor (`Load`), `OnSettingsClick`, `ApplyPreset`, mode switch | every handler | live settings used by the pipeline |
| `_unlocked` | `bool` | ctor (settings usable), `OnSettingsClick` (OK) | button enable gate | ask for Settings only when they are missing or unusable |
| `_slicing` | `bool` | `RunPipeline` | `RefuseWhileSlicing`, `OnRebuildDebounceElapsed` | no settings change or second slice mid-run |
| `_lastResult` | `SpiralResult` | runners (`RunSliceAndBake`, `RunLayerSlice`) | `OnAnalyzeClick`, `OnSendToRoboDKClick`, post-slice check | toolpath cache for Analyze + Send |
| `_lastGeometry` | `GeometrySelection` | runners | `OnAnalyzeClick` (heatmap), `OnSettingsClick` (marker re-bake) | scaled selection used by heatmap display |
| `_lastRawGeometry` | `GeometrySelection` | `RunPipeline` (post-translate, pre-shrinkage) | `OnSettingsClick` auto-rebuild + Slice 2f geometry-change handler + filter | input for full-pipeline regenerate after settings/geometry change |
| `_lastSliceOutOfBounds` | `bool` | post-slice check (Slice 2d) | `OnSendToRoboDKClick` (block), `RunPipeline` result (stops Run all) | gate to prevent robot crash |
| `_lastSliceSettingsKey`, `_partChangedSinceSlice` | `string`, `bool` | `FinishSlice`; `OnRhinoObjectReplaced` (reset in `RunPipeline`) | `OnSendToRoboDKClick` (block) | never send a toolpath that no longer matches the part or settings |
| `_lastTranslationNote` | `string` | RunPipeline | `WithTranslationNote` (consumed once) | stash translation+scale message so completion status can append it |
| `_hasSentToRoboDK` | `bool` | `PerformSendToRoboDK` (on success) | `RegenerateAfterSettingsChange` (warns once, then resets) | RoboDK holds a program the user has not been told is out of date |
| `_sendCount` | `int` | `PerformSendToRoboDK` | `OnSendFinished` | an answer to an earlier send is ignored |
| `_gatedControls` | `List<Control>` | `BuildUI` | `OnSettingsClick` (unlock), `ApplyLockState` (repaint) | controls disabled while `_unlocked` is false |
| `_console` | `CciConsole` | `BuildUI` | `SetStatus`, `SetDetail` | status log (keeps last 200 lines; replaced the status/detail labels) |
| `_node1` / `_node2` / `_node3` | `CciRailNode` | `BuildRail` | `ApplyLockState`, end of slice / analyze / send | 01/02/03 step state (Locked / Idle / Active / Done) |
| `_presetChips`, `_modeSeg`, `_analysisChannel` | `CciSegmented` | `BuildUI`, `BuildRail` | `ApplyPreset`, mode handler, `OnAnalyzeClick`; synced by `RefreshFromSettings` | panel-level selectors mirroring settings |
| `_materialPreset`, `_materialMeta`, `_sliceSub`, `_sendSub` | `Label` | `BuildMaterialCard`, `BuildRail` | `RefreshMaterialCard`, `RefreshStepSubs` | readouts of the current settings on the card and step subtitles |
| `_suppressGeometryChangeRebuild` | `bool` | wraps `doc.Objects.Transform` in RunPipeline | `OnRhinoObjectReplaced` handler | recursion guard (Slice 2f) — prevents our own auto-translate from re-firing the geometry-change rebuild → infinite loop |
| `_rebuildDebounce` | `UITimer` | ctor (Interval = 0.5s) | `OnRhinoObjectReplaced` (Start/Stop) → `OnRebuildDebounceElapsed` | Slice 2f — coalesces a continuous Gumball drag into ONE rebuild on release |

---

## 7. Where to look when fixing X

| Symptom | First file to open |
|---|---|
| Settings dialog field added/changed | `Settings/SettingsDialog.cs` + `Models/<the relevant settings class>.cs` + `Models/PipelineSettings.cs` if a new top-level group |
| New settings preset | `Models/ClayPresets.cs` |
| Slice pipeline orchestration | `UI/CCL_Clay3DPPanel.cs` → `OnSliceClick` / `RunPipeline` (Slice 2e) |
| Spiral toolpath generation | `Core/SpiralInterpolator.cs` + `Core/FrameComputer.cs` |
| Layer mode + bracing | `UI/CCL_Clay3DPPanel.cs` → `RunLayerSlice` + `Zigzag/` |
| Build volume / part-fits-cell logic | `Analysis/BuildVolumeCheck.cs` + post-slice block in `OnSliceClick` |
| Generated Rhino layers, baked objects, clay preview | `Baking/` |
| Heatmap colors | `Analysis/HeatmapDisplay.cs` — scoring and colours |
| RoboDK send / launch issues | `RoboDK/RoboDKSubprocess.cs` (Python script generator) + `UI/CCL_Clay3DPPanel.cs` → `PerformSendToRoboDK` |
| "Ready" / "incomplete" / "failed" after a send | `RoboDK/SendResult.cs`, the `RESULT` lines in the script, `OnSendFinished` in the panel |
| Run all summary, print time | `Analysis/PrintSummary.cs` + `UI/PrintSummaryDialog.cs` |
| Notes and blocked OK in Settings | `Settings/SettingsDialog.cs` → `CheckValues` |
| Status messages / console | `UI/CCL_Clay3DPPanel.cs` → `SetStatus`, `SetDetail`, `WithTranslationNote`; drawing in `UI/Controls/CciConsole.cs` |
| Panel layout, rail states, preset chips / mode switch | `UI/CCL_Clay3DPPanel.cs` → `BuildUI`, `BuildHeader`, `BuildRail`, `ApplyLockState`, `RefreshFromSettings` |
| Look of a control (colour, font, spacing) | `UI/CciTheme.cs` first, then the control in `UI/Controls/`; check it in `CciGallery` |
| Version shown in the panel | `CCL_Clay3DP.csproj` `<Version>` (read by `CciBadge.ForPluginVersion`) |
| Toolpath spacing / seams | `Core/SpiralInterpolator.cs` (spiral), `Core/LayerToolpath.cs` (layer mode), `Core/FlatFrames.cs` (skirt + base) |
| Bracing shape / contact count / offset | `Zigzag/ZigzagGenerator.cs` + `Models/ClayBeadGeometry.cs` |
| G-code: HSC, extruder on/off timing, retracts | `PostProcessor/KUKA_CNC_2_1_ISG_CCL_3DP_WIP_MS_S_INT_HSC_WAIT_S_DELAY.py` (then copy it into RoboDK's `Posts\`) |

---

## 8. Recent history (context for understanding decisions)

### Unreleased (after v1.3.0-alpha)

| Change | What landed | Why it matters here |
|---|---|---|
| Code clean-up | `Baking/`, `BuildVolumeDialog`, `LayerToolpath`, `FlatFrames`; duplicates merged; unused analyzer removed | Toolpaths and RoboDK output are unchanged |
| Ready-to-use panel | Settings only has to be opened when the saved ones are missing or unusable; chips and mode switch save and re-slice | `_unlocked` starts from the settings' state, not from a click |
| Safe Send | `_lastSliceSettingsKey`, `_partChangedSinceSlice`, `_slicing` | Send can't use the toolpath of another part or other settings |
| Run all summary | `PrintSummary` + `PrintSummaryDialog` | Nothing is sent without a second click |
| RoboDK's answer | `SendResult`, polled from the script's log | RoboDK can create a valid program that stops partway; only the status tells |
| CI | `build.yml` on push / PR: build, `dotnet test Tests`, post-processor syntax | Catches mistakes before a version is installed. Only what runs without Rhino; slicing is not covered |
| Rhino checks | `RhinoTests` runs the real panel in hidden Rhino 8 processes, one per group, and compares toolpaths with `toolpaths.txt` | What GitHub can't test. The panel's questions and the hand-over to RoboDK are `protected virtual`, so `TestPanel` can answer them and never sends |

### v1.3.0-alpha

| Change | What landed | Why it matters here |
|---|---|---|
| CCI panel redesign | Workflow-rail panel from custom `Cci*` Drawables; console replaces labels; `CciGallery` command | Panel layout now lives in `BuildUI` + builders; handlers and gating unchanged. Full handoff in `docs/ui-redesign/` |
| Version badge | `CciBadge.ForPluginVersion()` reads the assembly informational version | Bumping the csproj is the only step needed to update the panel |
| #22 mm frame spacing | `FrameSpacingMm` replaces `FramesPerLayer` everywhere | Old JSON key is silently dropped (no conversion — depends on perimeter); users get the 10 mm default |
| #22 spiral sampling | Arc-length walk, shared-centroid seams, constrained surface projection | Ray-cast sampling was tried first and dropped: it cut across non-convex contours |
| #11 bracing | `BracingContactPoints`, `SinusoidalBracing`, W/2 "french kiss" offset | Bracing density independent of toolpath density; bead width has one source (`ClayBeadGeometry.ComputeWidth`) |
| Post processor | Retract lookahead; HSC 0.2 mm / 5° | Retract detection is by feed-rate jump because RoboDK's CNC import has no MoveJ for retracts |
| CI | gitleaks workflow on push / PR | Third layer of secret protection alongside GitHub scanning and the local pre-commit hook |

### v1.2.0-alpha (2026-05-03)

| Slice | What landed | Why it matters here |
|---|---|---|
| 1 | Landscape 3-col SettingsDialog layout, nozzle moved to Tool group, Robot/Printer→Robot/Extruder | Dialog structure mirrors the conceptual sections in this doc |
| 2a | `WaterPercent` field (recorded only) | New Material section field; downstream behaviour deferred until lab experiments produce a curve |
| 2b | Shrinkage compensation toggle + pipeline scale | The reason `_lastRawGeometry` exists — compounding shrinkage on auto-rebuild was the bug |
| 2d | Build-volume check + Send block + popups | Catches oversized scaled parts before they crash the robot. New `Analysis/BuildVolumeCheck.cs` |
| 2e | `RunPipeline` extraction + Settings auto-rebuild via full pipeline | Fixes shrinkage not refreshing on settings change. Single entry point for all three pipeline triggers |
| 2f | `RhinoDoc.ReplaceRhinoObject` subscription + 500 ms debounce + recursion guard | Auto-rebuild on Gumball edits — no need to click Slice after rescaling a part |
| 3 | `BuildVolumeSettings` Width × Depth × Height + `[JsonExtensionData]` migration | Simpler dialog (3 fields not 5); JSON migration pattern for future schema changes |
| 5a | Layer height ≤ bead diameter rejected with popup | Physical-feasibility gate at top of RunPipeline + Preview |
| 5b | Skirt + Base layers added to Preview Clay Model source | Preview now reflects the full clay deposition, not just the part body |
| 5c | Elliptical pipe in Preview when layer < bead (W = D²/H, area-conserved) | New `BuildEllipticalTube` helper; matches the physical reality of a squashed bead |

### Pending after v1.3.0-alpha

- **Settings dialog in the CCI style** — wire `CciToggle` / `CciStepper` in place of stock checkboxes and steppers; drive `CciProgress` from the slicer.
- **Rhino 9 / .NET 10** (#25) — the plugin still targets `net48` for Rhino 8.
- **Slice 2c** — calibration database (schema covers shrinkage + water-% experiments + nozzle observations; format still open).
- **Slice 4** — Tool/Nozzle section expansion. Aligns with #12 (drop-down for various nozzles).
- **Chamotte %** field on Material section — supplier-label data, affects max wall height + nozzle wear.
