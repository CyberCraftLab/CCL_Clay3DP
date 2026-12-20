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

using System;
using System.Collections.Generic;
using Eto.Forms;
using Eto.Drawing;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.UI;
using CCL_Clay3DP.Analysis;
using CCL_Clay3DP.Baking;
using CCL_Clay3DP.Core;
using CCL_Clay3DP.Models;
using CCL_Clay3DP.Settings;
using CCL_Clay3DP.UI.Controls;
using CCL_Clay3DP.Zigzag;

namespace CCL_Clay3DP.UI
{
    [System.Runtime.InteropServices.Guid("b3a7c1d2-4e5f-6a7b-8c9d-0e1f2a3b4c5d")]
    public class CCL_Clay3DPPanel : Panel
    {
        private PipelineSettings _settings;

        // ---- CCI redesign UI (Workflow Rail, Direction A) --------------
        // Status console replaces the old status/detail labels.
        private CciConsole _console;
        // Analysis channel: was a DropDown, now the Clay/Robot/Both segmented.
        private CciSegmented _analysisChannel;
        // Rail nodes — kept as fields so the workflow handlers can drive
        // their idle/active/done/locked state.
        private CciRailNode _node1;
        private CciRailNode _node2;
        private CciRailNode _node3;
        // Panel-level mode + preset selectors (mirror the Settings values).
        private CciSegmented _modeSeg;
        private CciSegmented _presetChips;
        // Material summary card text + per-step subtitles (refreshed from settings).
        private Label _materialPreset;
        private Label _materialMeta;
        private Label _sliceSub;
        private Label _sendSub;
        // Action buttons, gated until Settings is reviewed once.
        private CciButton _sliceBtn;
        private CciButton _analyzeBtn;
        private CciButton _sendBtn;
        private CciButton _runAllBtn;
        private CciButton _previewBtn;
        // Brand logo, loaded once from the embedded resource.
        private Eto.Drawing.Bitmap _logo;

        private SpiralResult _lastResult;
        private GeometrySelection _lastGeometry;

        // Stash the "translated X mm to origin" note so the completion
        // status can append it after RunSliceAndBake / RunLayerSlice
        // overwrite the panel's status with their own progress messages.
        private string _lastTranslationNote;

        // Set true when the post-slice toolpath exceeds the configured
        // build volume on any axis. OnSendToRoboDKClick checks this to
        // block sends that would crash the robot. Reset to false at the
        // top of every RunPipeline so each run is judged fresh.
        private bool _lastSliceOutOfBounds = false;

        // What _lastResult was sliced from: the settings that shape a
        // toolpath (see SlicingSettingsKey), and whether the part was edited
        // since. Send refuses a toolpath that no longer matches.
        private string _lastSliceSettingsKey;
        private bool _partChangedSinceSlice = false;

        // A slice is running, possibly waiting for an answer from the user.
        private bool _slicing = false;

        // Post-auto-translate, PRE-shrinkage cached selection. Used by
        // the auto-rebuild paths so a settings or geometry change re-runs
        // the full pipeline (shrinkage scale + checks + slice) on the
        // same geometry without re-prompting the user to pick it.
        // Distinct from _lastGeometry, which the runners overwrite with
        // the post-shrinkage scaled selection (used by the heatmap
        // analyzer) — re-applying shrinkage to an already-scaled
        // selection would compound the scale.
        private GeometrySelection _lastRawGeometry;

        // Set true around our own doc.Objects.Transform call (the auto-
        // translate inside RunPipeline) so the ReplaceRhinoObject handler
        // ignores the event we triggered ourselves. Without this, the
        // auto-translate would re-fire the handler → rebuild → transform
        // → infinite loop. Rhino fires ReplaceRhinoObject synchronously
        // during the transform, so a simple bool flag is sufficient.
        private bool _suppressGeometryChangeRebuild = false;

        // Debounces the geometry-change auto-rebuild trigger so dragging
        // the Gumball (which fires ReplaceRhinoObject many times per
        // second) only kicks off ONE rebuild when the user releases.
        // 500 ms is long enough that a continuous drag coalesces, short
        // enough to feel responsive after a single click-and-drop edit.
        private UITimer _rebuildDebounce;

        // Workflow controls, disabled while _unlocked is false. The panel
        // starts unlocked when the saved settings are usable; otherwise the
        // user has to save Settings first.
        private readonly List<Control> _gatedControls = new List<Control>();
        private bool _unlocked;

        public CCL_Clay3DPPanel()
        {
            _settings = SettingsManager.Load();
            string lockedReason =
                SettingsManager.LoadProblem != null
                    ? "Saved settings could not be read — using defaults. Open Settings for details."
                : !SettingsManager.HasSavedSettings
                    ? "Open Settings to begin"
                : LayerExceedsBead
                    ? "Layer height is larger than the bead — open Settings to begin"
                : null;
            _unlocked = lockedReason == null;
            BuildUI();
            _console.AddLine(lockedReason ?? "Ready — pick a part to slice",
                _unlocked ? CciConsole.LineKind.Normal : CciConsole.LineKind.Warn);

            // Debounced auto-rebuild on source-geometry transform.
            // Subscribe to the global Rhino event; the handler filters
            // for our cached _lastRawGeometry.SourceObjectId. Both the
            // subscription and the timer are released in Dispose so a
            // panel close + re-open doesn't stack handlers or fire on
            // a disposed timer.
            _rebuildDebounce = new UITimer { Interval = 0.5 };
            _rebuildDebounce.Elapsed += OnRebuildDebounceElapsed;
            RhinoDoc.ReplaceRhinoObject += OnRhinoObjectReplaced;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                RhinoDoc.ReplaceRhinoObject -= OnRhinoObjectReplaced;
                if (_rebuildDebounce != null)
                {
                    _rebuildDebounce.Elapsed -= OnRebuildDebounceElapsed;
                    _rebuildDebounce.Dispose();
                    _rebuildDebounce = null;
                }
            }
            base.Dispose(disposing);
        }

        // Rebuilt for the CCI redesign (handoff Screen 1, Direction A —
        // "Workflow Rail"). Same handlers/state as before; only the layout
        // and the controls change. Top→bottom: header · material card ·
        // preset chips · mode segmented · 01/02/03 rail · secondary actions ·
        // status console. Hosted in a vertical Scrollable so it survives any
        // dock height.
        private void BuildUI()
        {
            BackgroundColor = CciTheme.Bg;

            var header = BuildHeader();
            var materialCard = BuildMaterialCard();

            _presetChips = new CciSegmented(
                new[] { "Porcelain", "Stoneware", "Earthenware" },
                CciSegmented.SegStyle.Chips, PresetIndex());
            _presetChips.SelectionChanged += (s, e) => ApplyPreset(_presetChips.SelectedText);

            _modeSeg = new CciSegmented(
                new[] { "Spiral slice", "Layer slice" },
                CciSegmented.SegStyle.Solid, _settings.Helix.SpiralSlice ? 0 : 1);
            _modeSeg.SelectionChanged += (s, e) =>
            {
                if (RefuseWhileSlicing())
                {
                    RefreshFromSettings();
                    return;
                }
                _settings.Helix.SpiralSlice = _modeSeg.SelectedIndex == 0;
                SaveAndRegenerate(_settings.Helix.SpiralSlice
                    ? "Mode set to spiral slice" : "Mode set to layer slice");
            };

            var rail = BuildRail();
            var secondary = BuildSecondary();
            _console = new CciConsole(visibleLines: 5);

            _gatedControls.Add(_sliceBtn);
            _gatedControls.Add(_analyzeBtn);
            _gatedControls.Add(_sendBtn);
            _gatedControls.Add(_runAllBtn);
            _gatedControls.Add(_previewBtn);
            _gatedControls.Add(_analysisChannel);
            _gatedControls.Add(_presetChips);
            _gatedControls.Add(_modeSeg);
            foreach (var c in _gatedControls) c.Enabled = _unlocked;

            var body = new StackLayout
            {
                Orientation = Orientation.Vertical,
                Spacing = CciTheme.SectionGap,
                Padding = new Padding(CciTheme.PanelPadding),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Items = { header, materialCard, _presetChips, _modeSeg, rail, secondary, _console },
            };

            Content = new Scrollable
            {
                Border = BorderType.None,
                ExpandContentWidth = true,
                ExpandContentHeight = false,
                BackgroundColor = CciTheme.Bg,
                Content = body,
            };

            RefreshFromSettings();
            ApplyLockState();
        }

        // ---- Workflow-rail builders -----------------------------------

        private const int MinWidthForBadge = 370;

        private Control BuildHeader()
        {
            _logo = PluginIcon.LoadLogo();
            var logoView = new Drawable { Size = new Size(24, 24) };
            logoView.Paint += (s, e) =>
            {
                // Black signet reads on a light disc (matches the design's
                // circular lockup), and survives the dark panel background.
                e.Graphics.FillEllipse(CciTheme.Heading, 0, 0, 24, 24);
                if (_logo != null)
                    e.Graphics.DrawImage(_logo, new RectangleF(2, 2, 20, 20));
            };

            var wordmark = new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = 0,
                VerticalContentAlignment = VerticalAlignment.Center,
                Items =
                {
                    new Label { Text = "Clay", TextColor = CciTheme.Heading, Font = CciTheme.Sans(16, CciTheme.CciWeight.Semibold) },
                    new Label { Text = "3DP", TextColor = CciTheme.Accent, Font = CciTheme.Sans(16, CciTheme.CciWeight.Semibold) },
                },
            };

            var left = new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = CciTheme.Space2,
                VerticalContentAlignment = VerticalAlignment.Center,
                Items = { logoView, wordmark },
            };

            var gear = new CciButton("Settings", CciButton.ButtonKind.Ghost) { Width = 84 };
            gear.Click += OnSettingsClick;

            var badge = CciBadge.ForPluginVersion();
            var right = new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = CciTheme.Space2,
                VerticalContentAlignment = VerticalAlignment.Center,
                Items = { badge, gear },
            };
            // The header is the widest row; without the badge the panel fits
            // a narrow dock instead of scrolling sideways.
            SizeChanged += (s, e) => badge.Visible = Width >= MinWidthForBadge;

            return new TableLayout
            {
                Rows = { new TableRow(new TableCell(left, true), new TableCell(right)) },
            };
        }

        private CciCard BuildMaterialCard()
        {
            _materialPreset = new Label { TextColor = CciTheme.Heading, Font = CciTheme.Sans(14, CciTheme.CciWeight.Semibold) };
            _materialMeta = new Label { TextColor = CciTheme.Muted, Font = CciTheme.Mono(10) };
            return new CciCard
            {
                Content = new StackLayout
                {
                    Orientation = Orientation.Vertical,
                    Spacing = 2,
                    Items =
                    {
                        new Label { Text = "CLAY MATERIAL", TextColor = CciTheme.Muted, Font = CciTheme.Sans(10, CciTheme.CciWeight.Medium) },
                        _materialPreset,
                        _materialMeta,
                    },
                },
            };
        }

        private Control BuildRail()
        {
            // 01 — Slice
            _node1 = new CciRailNode("01", CciRailNode.NodeState.Locked, connectorBelow: true);
            _sliceSub = StepSub();
            _sliceBtn = new CciButton("Pick geometry & slice", CciButton.ButtonKind.Primary);
            _sliceBtn.Click += OnSliceClick;
            var body1 = StepBody("Slice", _sliceSub, _sliceBtn);

            // 02 — Analyze
            _node2 = new CciRailNode("02", CciRailNode.NodeState.Locked, connectorBelow: true);
            _analysisChannel = new CciSegmented(
                new[] { "Clay", "Robot", "Both" }, CciSegmented.SegStyle.Solid, 0);
            _analyzeBtn = new CciButton("Analyze printability", CciButton.ButtonKind.Ghost);
            _analyzeBtn.Click += OnAnalyzeClick;
            var analyzeSub = StepSub();
            analyzeSub.Text = "Printability heatmap on the mesh";
            var body2 = StepBody("Analyze", analyzeSub, _analysisChannel, _analyzeBtn);

            // 03 — Send to RoboDK
            _node3 = new CciRailNode("03", CciRailNode.NodeState.Locked, connectorBelow: false);
            _sendSub = StepSub();
            _sendBtn = new CciButton("Send to RoboDK", CciButton.ButtonKind.Primary);
            _sendBtn.Click += OnSendToRoboDKClick;
            var body3 = StepBody("Send to RoboDK", _sendSub, _sendBtn);

            RefreshStepSubs();

            // Vertical spacing 0 so the rail-node connectors run continuously
            // from one step into the next.
            return new TableLayout
            {
                Spacing = new Size(10, 0),
                Rows =
                {
                    new TableRow(new TableCell(_node1), new TableCell(body1, true)),
                    new TableRow(new TableCell(_node2), new TableCell(body2, true)),
                    new TableRow(new TableCell(_node3), new TableCell(body3, true)),
                },
            };
        }

        private Control BuildSecondary()
        {
            _runAllBtn = new CciButton("Run all", CciButton.ButtonKind.Ghost);
            _runAllBtn.Click += OnRunAllClick;
            _previewBtn = new CciButton("Preview clay", CciButton.ButtonKind.Ghost);
            _previewBtn.Click += OnPreviewClayModelClick;
            return new TableLayout
            {
                Spacing = new Size(CciTheme.Space2, 0),
                Rows = { new TableRow(new TableCell(_runAllBtn, true), new TableCell(_previewBtn, true)) },
            };
        }

        private static Label StepSub()
        {
            return new Label { TextColor = CciTheme.Muted, Font = CciTheme.Mono(10) };
        }

        private static Control StepBody(string title, params Control[] controls)
        {
            var stack = new StackLayout
            {
                Orientation = Orientation.Vertical,
                Spacing = CciTheme.Space1 + 2,
                Padding = new Padding(0, 2, 0, 12),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            stack.Items.Add(new Label
            {
                Text = title,
                TextColor = CciTheme.Heading,
                Font = CciTheme.Sans(13, CciTheme.CciWeight.Semibold),
            });
            foreach (var c in controls)
                stack.Items.Add(c);
            return stack;
        }

        // ---- State / refresh helpers ----------------------------------

        private bool LayerExceedsBead => PipelineSettings.LayerExceedsBead(
            _settings.Helix.LayerHeight, _settings.Clay.BeadDiameter);

        private int PresetIndex()
        {
            switch (_settings.Clay.PresetName)
            {
                case "Porcelain": return 0;
                case "Earthenware": return 2;
                default: return 1; // Stoneware (and Custom) land on Stoneware
            }
        }

        // Apply a preset's own fields, leaving the user's water % / shrinkage
        // choices intact (mirrors the Settings dialog's OnPresetChanged).
        // Asks first when that would overwrite values the user has edited.
        private void ApplyPreset(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            var clay = _settings.Clay;
            var preset = ClayPresets.Get(name);
            if (RefuseWhileSlicing() || !ConfirmReplaceEditedClay(preset))
            {
                RefreshFromSettings();
                return;
            }
            clay.PresetName = preset.PresetName;
            clay.BeadDiameter = preset.BeadDiameter;
            clay.MaxOverhangAngle = preset.MaxOverhangAngle;
            clay.MaterialDensity = preset.MaterialDensity;
            SaveAndRegenerate($"Preset set to {preset.PresetName}");
        }

        private bool ConfirmReplaceEditedClay(ClayMaterialSettings next)
        {
            var now = _settings.Clay;
            bool edited = !ClayPresets.All.TryGetValue(now.PresetName ?? "", out var original)
                || now.BeadDiameter != original.BeadDiameter
                || now.MaxOverhangAngle != original.MaxOverhangAngle
                || now.MaterialDensity != original.MaterialDensity;
            if (!edited) return true;

            return ShowMessage(
                $"Switching to {next.PresetName} replaces your own clay values:\n\n" +
                $"Bead diameter: {now.BeadDiameter:0.##} → {next.BeadDiameter:0.##} mm\n" +
                $"Max overhang: {now.MaxOverhangAngle:0.##} → {next.MaxOverhangAngle:0.##}°\n" +
                $"Density: {now.MaterialDensity:0.##} → {next.MaterialDensity:0.##} g/cm³\n\n" +
                "Switch anyway?",
                "Replace your clay values?",
                MessageBoxButtons.YesNo, MessageBoxType.Question,
                MessageBoxDefaultButton.No) == DialogResult.Yes;
        }

        // A panel selector changed _settings: keep the change for the next
        // session and bring the toolpath up to date.
        private void SaveAndRegenerate(string status)
        {
            RefreshFromSettings();
            ApplyLockState();
            try
            {
                SettingsManager.Save(_settings);
                SetStatus(status);
            }
            catch (Exception ex)
            {
                SetStatus($"{status}, but it could not be saved: {ex.Message}");
            }
            RegenerateAfterSettingsChange();
        }

        // The panel stays clickable while a slice runs or waits for an answer
        // in the command line. Changing settings then would mix old and new.
        private bool RefuseWhileSlicing()
        {
            if (_slicing) SetStatus("Finish or cancel the current slice first");
            return _slicing;
        }

        private void RefreshMaterialCard()
        {
            _materialPreset.Text = string.IsNullOrEmpty(_settings.Clay.PresetName)
                ? "Custom" : _settings.Clay.PresetName;
            string shrink = (_settings.Clay.EnableShrinkageCompensation
                             && _settings.Clay.ShrinkagePercent > 0)
                ? $"  ·  +{_settings.Clay.ShrinkagePercent:0.#}% shrink" : string.Empty;
            _materialMeta.Text =
                $"⌀{_settings.Clay.BeadDiameter:0.#}mm  ·  {_settings.Clay.MaxOverhangAngle:0}° max{shrink}";
        }

        private void RefreshStepSubs()
        {
            _sliceSub.Text =
                $"{(_settings.Helix.SpiralSlice ? "Spiral" : "Layer")}  ·  " +
                $"{_settings.Helix.LayerHeight:0.#}mm layer  ·  " +
                $"{(_settings.Helix.DirectionCCW ? "CCW" : "CW")}";
            var extras = new List<string>();
            if (_settings.Base.EnableBase) extras.Add($"Base {_settings.Base.LayerCount} layers");
            if (!_settings.Helix.SpiralSlice && _settings.Helix.OuterWallBracing) extras.Add("Bracing");
            if (extras.Count > 0) _sliceSub.Text += "\n" + string.Join("  ·  ", extras);
            _sendSub.Text =
                $"Nozzle {_settings.Robot.NozzleTool}  ·  S{_settings.Robot.SpindleSpeed:0}\n" +
                $"{_settings.Robot.FeedRate:0.#}mm/s print  ·  {_settings.Robot.TravelSpeed:0.#}mm/s travel";
        }

        // Pull panel selectors + readouts back in line with _settings (after
        // a settings save, or at first build). Quiet selector sets so we don't
        // re-fire ApplyPreset / mode handlers.
        private void RefreshFromSettings()
        {
            _presetChips.SetSelectedQuiet(PresetIndex());
            _modeSeg.SetSelectedQuiet(_settings.Helix.SpiralSlice ? 0 : 1);
            RefreshMaterialCard();
            RefreshStepSubs();
        }

        // Drive the locked vs. unlocked look from _unlocked. Locked:
        // all three nodes dimmed. Unlocked: step 01 active, 02/03 idle.
        private void ApplyLockState()
        {
            bool r = _unlocked;
            _node1.State = r ? CciRailNode.NodeState.Active : CciRailNode.NodeState.Locked;
            _node2.State = r ? CciRailNode.NodeState.Idle : CciRailNode.NodeState.Locked;
            _node3.State = r ? CciRailNode.NodeState.Idle : CciRailNode.NodeState.Locked;
            // Cci controls read Enabled in Paint but don't auto-repaint on the
            // Enabled flag flipping — nudge them.
            foreach (var c in _gatedControls) c.Invalidate();
        }

        private void OnSettingsClick(object sender, EventArgs e)
        {
            if (RefuseWhileSlicing()) return;
            if (SettingsManager.LoadProblem != null)
            {
                ShowMessage(SettingsManager.LoadProblem,
                    "Saved settings could not be read",
                    MessageBoxButtons.OK, MessageBoxType.Warning);
            }

            var dialog = new SettingsDialog(_settings);
            // ShowModal() with no parent centers on the screen rather than
            // on the docked panel.
            if (!dialog.ShowModal()) return;

            _settings = SettingsManager.Load();

            if (!_unlocked)
            {
                _unlocked = true;
                foreach (var c in _gatedControls) c.Enabled = true;
            }

            // Re-sync the panel selectors/readouts with the (possibly changed)
            // settings, and refresh the locked/active node look.
            RefreshFromSettings();
            ApplyLockState();

            SetStatus("Settings saved");

            // Always re-bake the build-volume wireframe so a Build Volume
            // settings change is visible even when there's nothing to
            // regenerate.
            if (RhinoDoc.ActiveDoc != null)
                ToolpathBaker.BakeBuildVolume(RhinoDoc.ActiveDoc, _settings.BuildVolume);

            RegenerateAfterSettingsChange();
        }

        private void RegenerateAfterSettingsChange()
        {
            // After a settings change, any previously generated output is
            // stale (was computed with the old settings). Policy: wipe
            // and regenerate via the full pipeline — same code path as
            // the Slice button — so shrinkage compensation, build-volume
            // checks, etc., all re-apply with the new settings.
            //
            // Exception: Layer Slice + Outer Wall Bracing prompts the user
            // mid-run for flip direction + offset distance. Spamming those
            // prompts on every unrelated settings change is annoying, so
            // we leave that combo for the user to kick off with Slice.
            var doc = RhinoDoc.ActiveDoc;
            if (doc == null) return;

            if (_lastResult == null && !GeneratedLayers.AnyContent(doc)) return;

            bool layerBracing = !_settings.Helix.SpiralSlice
                && _settings.Helix.OuterWallBracing;

            if (_lastRawGeometry != null && !layerBracing)
            {
                // Auto-rebuild via the full pipeline. The geometry is
                // already at origin from the previous slice, so the
                // pipeline's auto-translate is a no-op and the status
                // line reads "Geometry already at origin · scaled +X% …".
                SetStatus("Settings changed — regenerating...");
                RhinoApp.Wait();
                RunPipeline(_lastRawGeometry);
            }
            else
            {
                // Either the user has not done a slice yet (no cached
                // geometry) or we're in the Layer+Bracing combo. Clear
                // the stale output, re-bake the marker if we still have
                // a reference, and tell the user to click Slice.
                GeneratedLayers.ClearAll(doc);
                _lastResult = null;
                _lastSliceOutOfBounds = false;
                if (_lastRawGeometry != null)
                    ToolpathBaker.BakePrintPositionMarker(doc, _lastRawGeometry);
                SetStatus(layerBracing
                    ? "Settings changed — click Slice to regenerate (Layer + Bracing needs interactive prompts)"
                    : "Generated layers cleared — click Slice to regenerate");
            }

            // RoboDK is never re-launched / re-sent automatically — that
            // is reserved for the explicit "Send to RoboDK" button (and
            // "Run All" while it exists). If the user previously sent a
            // job in this session, the RoboDK side is now stale; tell
            // them, once per send, so they don't accidentally simulate /
            // run the old program.
            if (_hasSentToRoboDK)
            {
                _hasSentToRoboDK = false;
                WarnRoboDKStaleAfterSettingsChange();
            }
        }

        private void OnSliceClick(object sender, EventArgs e) => PickAndSlice();

        /// <summary>Let the user pick a part and slice it. True when that
        /// part now has a toolpath that may be sent.</summary>
        private bool PickAndSlice()
        {
            SetStatus("Selecting geometry...");
            var selection = PickPart();
            if (selection == null)
            {
                SetStatus("Cancelled");
                return false;
            }

            // Everything else — gates, transforms, checks, slice, bake —
            // lives in RunPipeline so the auto-rebuild paths (settings
            // change, source-geometry transform) can re-run the same
            // logic against the cached _lastRawGeometry.
            return RunPipeline(selection);
        }

        /// <summary>
        /// The full slice pipeline. Called from OnSliceClick (after a
        /// fresh user pick) and from OnSettingsClick's auto-rebuild
        /// branch (with the cached _lastRawGeometry).
        ///
        /// Steps, in order:
        ///   1. Outer Wall Bracing gate (free-form rejection — early so
        ///      we don't mutate the doc on a doomed run).
        ///   2. Reset _lastSliceOutOfBounds (every run is judged fresh).
        ///   3. Clear any previously generated output + cached result.
        ///   4. Auto-translate to world origin (PrusaSlicer convention).
        ///      Idempotent — already-at-origin geometry is a no-op.
        ///   5. Cache the post-translate selection in _lastRawGeometry
        ///      (pre-shrinkage — re-applying shrinkage to an already-
        ///      scaled selection would compound the scale).
        ///   6. Apply shrinkage compensation if enabled (uniform XYZ
        ///      about Point3d.Origin, which coincides with the part
        ///      footprint centroid on Z=0 after auto-translate).
        ///   7. Bake PrintPositionMarker + BuildVolume wireframes.
        ///   8. Pre-slice build-volume check + popup.
        ///   9. Run the slice (Spiral or Layer mode).
        ///  10. Post-slice build-volume check + popup + Send-block flag.
        ///
        /// Returns true when the selection now has a toolpath that may be
        /// sent; false when a check refused it, the user cancelled, the
        /// slice failed or the toolpath leaves the build volume. After a
        /// refusal by step 0 or 1 the previous result is still in place.
        /// </summary>
        private bool RunPipeline(GeometrySelection selection)
        {
            if (RefuseWhileSlicing()) return false;
            _slicing = true;
            try
            {
                return CheckAndSlice(selection);
            }
            finally
            {
                _slicing = false;
            }
        }

        private bool CheckAndSlice(GeometrySelection selection)
        {
            // 0) Physical-feasibility gate. A layer height larger than
            // the bead diameter means the extruder is asked
            // to span a vertical gap larger than the bead's own
            // diameter — the bead would float in mid-air and not bond
            // to the previous layer. Reject early; user must adjust
            // either the layer height or the bead diameter in Settings.
            // Tiny epsilon so equal-to-diameter (layer == bead, perfect
            // squash-flush) is allowed.
            if (LayerExceedsBead)
            {
                ShowMessage(
                    $"Layer height ({_settings.Helix.LayerHeight:F2} mm) exceeds " +
                    $"bead diameter ({_settings.Clay.BeadDiameter:F2} mm).\n\n" +
                    "This is physically impossible — clay can't span a vertical " +
                    "gap larger than its own diameter; the bead would not bond " +
                    "to the previous layer.\n\n" +
                    "Adjust either the layer height (lower) or the bead diameter " +
                    "(higher) in Settings, then click Slice again.",
                    "Layer height exceeds bead diameter",
                    MessageBoxButtons.OK, MessageBoxType.Warning);
                SetStatus("Layer height > bead diameter — slice cancelled");
                return false;
            }

            // 1) Outer Wall Bracing gate — bracing's per-layer
            // DivideByCount + seam-align algorithm only behaves on ruled
            // / extrudable geometry. On free-form (sphere, organic Brep)
            // the seam wanders between layers and the bracing twists
            // into junk. Reject before mutating anything.
            if (!_settings.Helix.SpiralSlice
                && _settings.Helix.OuterWallBracing
                && !GeometryCurvature.IsRuled(selection))
            {
                ShowMessage(
                    "Outer Wall Bracing requires ruled / extruded geometry "
                    + "(cylinders, prisms, cones, planar extrusions). The "
                    + "selected part is free-form (has curvature in more "
                    + "than one parametric direction).\n\n"
                    + "Disable Outer Wall Bracing in Settings, or pick a "
                    + "ruled-surface part, then click Slice again.",
                    "Outer Wall Bracing not permitted",
                    MessageBoxButtons.OK, MessageBoxType.Warning);
                SetStatus("Bracing not permitted on free-form geometry — slice cancelled.");
                return false;
            }

            // 2) Reset Send-block gates.
            _lastSliceOutOfBounds = false;
            _partChangedSinceSlice = false;

            // 3) Clean slate.
            var doc = RhinoDoc.ActiveDoc;
            _lastResult = null;
            if (doc != null) GeneratedLayers.ClearAll(doc);

            // 4) Auto-translate to origin (idempotent for already-at-
            // origin geometry). Mirrors PrusaSlicer / Cura behavior;
            // the move is undoable with Ctrl+Z. The suppress flag keeps
            // our own transform from re-triggering the geometry-change
            // auto-rebuild handler (would otherwise infinite-loop).
            double translationDistance;
            var translation = ComputePrintingTranslation(
                selection, out translationDistance);
            if (doc != null && translationDistance >= 0.001
                && selection.SourceObjectId != Guid.Empty)
            {
                _suppressGeometryChangeRebuild = true;
                try
                {
                    doc.Objects.Transform(
                        selection.SourceObjectId, translation, true);
                }
                finally
                {
                    _suppressGeometryChangeRebuild = false;
                }
            }
            var printingSelection = selection.Transformed(translation);

            // 5) Cache the post-translate, pre-shrinkage selection so
            // OnSettingsClick can auto-rebuild without re-prompting.
            _lastRawGeometry = printingSelection;

            // 6) Shrinkage compensation. The user's source Rhino object
            // stays at design size; only this in-memory copy grows.
            double shrinkageScaleApplied = 1.0;
            if (_settings.Clay.EnableShrinkageCompensation
                && _settings.Clay.ShrinkagePercent > 0.0
                && _settings.Clay.ShrinkagePercent < 100.0)
            {
                shrinkageScaleApplied =
                    1.0 / (1.0 - _settings.Clay.ShrinkagePercent / 100.0);
                var shrinkageScale = Transform.Scale(
                    Point3d.Origin, shrinkageScaleApplied);
                printingSelection = printingSelection.Transformed(shrinkageScale);
            }

            // 7) Bake markers (build volume bake also surfaces any
            // build-volume settings change immediately).
            if (doc != null)
            {
                ToolpathBaker.BakePrintPositionMarker(doc, printingSelection);
                ToolpathBaker.BakeBuildVolume(doc, _settings.BuildVolume);
            }
            string translationMsg = translationDistance < 0.001
                ? "Geometry already at origin"
                : $"Geometry translated {translationDistance:F1} mm to " +
                  "origin for printing";
            if (shrinkageScaleApplied > 1.0)
            {
                double upscalePct = (shrinkageScaleApplied - 1.0) * 100.0;
                translationMsg +=
                    $" · scaled +{upscalePct:F1}% for " +
                    $"{_settings.Clay.ShrinkagePercent:F1}% shrinkage compensation";
            }
            _lastTranslationNote = translationMsg;
            SetStatus(translationMsg);

            // 8) Pre-slice build-volume check (fast fail on geometry
            // bbox; post-slice check uses the actual toolpath).
            var geomBbox = printingSelection.GetBoundingBox();
            var preOverflow = BuildVolumeCheck.Check(geomBbox, _settings.BuildVolume);
            if (preOverflow.HasOverflow)
            {
                if (!ConfirmOversizedSlice(preOverflow))
                {
                    SetStatus("Slice cancelled — geometry exceeds build volume");
                    return false;
                }
            }

            // 9) Run slice.
            if (_settings.Helix.SpiralSlice)
                RunSliceAndBake(printingSelection);
            else
                RunLayerSlice(printingSelection);

            // 10) Post-slice build-volume check. Authoritative — uses
            // the full frame stream (skirt + base + part). On overflow,
            // popup + arm Send-block flag. Slice stays baked so user
            // can see exactly where it overflows.
            if (_lastResult != null && _lastResult.Frames.Count > 0)
            {
                var pathBbox = BuildVolumeCheck.FrameStreamBoundingBox(_lastResult);
                var postOverflow = BuildVolumeCheck.Check(pathBbox, _settings.BuildVolume);
                if (postOverflow.HasOverflow)
                {
                    _lastSliceOutOfBounds = true;
                    NotifySendBlocked(postOverflow);
                    SetStatus("Toolpath exceeds build volume — Send to RoboDK blocked");
                }
            }

            // Rail: a successful slice marks step 01 done and activates 02.
            bool sliced = _lastResult != null && _lastResult.Frames.Count > 0;
            if (sliced)
            {
                _node1.State = CciRailNode.NodeState.Done;
                if (_unlocked && _node2.State != CciRailNode.NodeState.Done)
                    _node2.State = CciRailNode.NodeState.Active;
            }
            return sliced && !_lastSliceOutOfBounds;
        }

        private void RunSliceAndBake(GeometrySelection selection)
        {
            try
            {
                SetStatus("Slicing contours...");

                // Progress callback: updates Rhino status bar
                // Throttle UI updates to avoid reentrancy crashes
                int lastReported = -1;
                var lastUpdateTime = DateTime.Now;
                Action<double> reportProgress = (pct) =>
                {
                    int percent = (int)(pct * 100);
                    if (percent == lastReported) return;
                    lastReported = percent;
                    Rhino.UI.StatusBar.UpdateProgressMeter(percent, true);
                    Rhino.UI.StatusBar.SetMessagePane($"CCL_Clay3DP: {percent}%");

                    // Only call Wait() at most once per 500ms to avoid crashes
                    var now = DateTime.Now;
                    if ((now - lastUpdateTime).TotalMilliseconds > 500)
                    {
                        lastUpdateTime = now;
                        RhinoApp.Wait();
                    }
                };

                Rhino.UI.StatusBar.ShowProgressMeter(0, 100, "CCL_Clay3DP", true, true);

                // The base (if enabled) is built first; the part is then
                // sliced from a copy raised onto it.
                var baseResult = BaseBuilder.BuildUnder(selection, _settings, out var part);

                var contours = ContourSlicer.Slice(
                    part,
                    _settings.Helix.LayerHeight,
                    _settings.Height.HeightOffsetBottom,
                    _settings.Height.HeightOffsetTop,
                    reportProgress);

                SetStatus($"Found {contours.Count} contours. Interpolating spiral...");

                // Generate the spiral toolpath. Brep + mesh are passed so
                // the interpolator can re-slice internally for surface
                // fidelity, independent of the user's print layer height
                // (which is the spiral's helical pitch).
                var spiralPoints = SpiralInterpolator.Interpolate(
                    contours,
                    _settings.Helix.FrameSpacingMm,
                    _settings.Helix.LayerHeight,
                    _settings.Helix.StartAngle,
                    _settings.Helix.DirectionCCW,
                    part.Brep,
                    part.Mesh,
                    progress: reportProgress);

                reportProgress(0.1);
                SetStatus($"Computing {spiralPoints.Count} frames...");

                // Frames face along the outward surface normal: the extruder
                // approaches the surface from outside.
                var frames = FrameComputer.ComputeFrames(
                    spiralPoints, part.Brep, part.Mesh, reportProgress);

                Rhino.UI.StatusBar.UpdateProgressMeter(85, true);
                Rhino.UI.StatusBar.SetMessagePane("CCL_Clay3DP: 85% — Creating spiral curve...");
                RhinoApp.Wait();
                var spiralCurve = SpiralInterpolator.CreateSpiralCurve(spiralPoints);

                Rhino.UI.StatusBar.UpdateProgressMeter(95, true);
                Rhino.UI.StatusBar.SetMessagePane("CCL_Clay3DP: 95% — Baking to document...");
                RhinoApp.Wait();

                var result = new SpiralResult
                {
                    ToolpathPoints = spiralPoints,
                    Frames = frames,
                    SpiralCurve = spiralCurve,
                    Contours = contours,
                    LayerCount = contours.Count,
                };
                ToolpathBaker.BakeSpiral(RhinoDoc.ActiveDoc, result);
                FinishSlice(selection, result, baseResult, contours[0]);

                Rhino.UI.StatusBar.UpdateProgressMeter(100, true);
                Rhino.UI.StatusBar.HideProgressMeter();
                SetStatus(WithTranslationNote("Spiral slice complete"));
                SetDetail(frames.Count);
            }
            catch (Exception ex)
            {
                Rhino.UI.StatusBar.HideProgressMeter();
                SetStatus($"Error: {ex.Message}");
                RhinoApp.WriteLine($"[CCL_Clay3DP] Spiral slice failed: {ex}");
            }
        }

        // Add what is printed before the part — the base with its own skirt, or
        // a skirt around the part's lowest contour — and make the result the
        // one Analyze and Send use.
        private void FinishSlice(
            GeometrySelection selection, SpiralResult result,
            BaseResult baseResult, Curve lowestContour)
        {
            var doc = RhinoDoc.ActiveDoc;
            if (baseResult != null)
            {
                result.SkirtCurve = baseResult.SkirtCurve;
                result.SkirtFrames = baseResult.SkirtFrames;
                result.BaseFrames = baseResult.Frames;
                result.BaseContourCurves = baseResult.ContourCurves;
                result.InfillCurves = baseResult.InfillCurves;
            }
            else
            {
                result.SkirtCurve = SkirtBuilder.BuildSkirt(lowestContour);
                result.SkirtFrames = FlatFrames.SampleLoop(
                    result.SkirtCurve, _settings.Helix.FrameSpacingMm);
            }
            ToolpathBaker.BakeSkirt(doc, result.SkirtCurve);
            ToolpathBaker.BakeBaseLayers(doc, baseResult);

            _lastGeometry = selection;
            _lastResult = result;
            _lastSliceSettingsKey = SlicingSettingsKey(_settings);
        }

        // The settings that shape a toolpath, as text to compare. Speeds,
        // nozzle and RoboDK paths are left out: they are applied when sending.
        private static string SlicingSettingsKey(PipelineSettings s) =>
            Newtonsoft.Json.JsonConvert.SerializeObject(new
            {
                s.Clay.BeadDiameter,
                s.Clay.EnableShrinkageCompensation,
                s.Clay.ShrinkagePercent,
                s.Height,
                s.Helix,
                s.Base,
                s.BuildVolume,
            });

        // Translation that lands the input bbox bottom-center at world
        // origin (XY centroid → 0,0; lowest Z → 0). Identity if bbox is
        // invalid or empty. `distance` is the magnitude of the translation,
        // used by the caller for status messages.
        private static Transform ComputePrintingTranslation(
            GeometrySelection part, out double distance)
        {
            distance = 0.0;
            var bbox = part.GetBoundingBox();
            if (!bbox.IsValid) return Transform.Identity;

            var center = bbox.Center;
            double dx = -center.X;
            double dy = -center.Y;
            double dz = -bbox.Min.Z;
            distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            return Transform.Translation(new Vector3d(dx, dy, dz));
        }

        private void OnAnalyzeClick(object sender, EventArgs e) => Analyze();

        /// <summary>Bake the heatmap. Null when there is nothing to analyze or
        /// it failed.</summary>
        private HeatmapResult Analyze()
        {
            try
            {
                if (_lastResult == null || _lastResult.Frames.Count == 0)
                {
                    SetStatus("No slice data. Run Slice first.");
                    return null;
                }

                var doc = RhinoDoc.ActiveDoc;
                if (doc == null) return null;

                // Parse channel from dropdown
                AnalysisChannel channel;
                switch (_analysisChannel.SelectedIndex)
                {
                    case 1: channel = AnalysisChannel.Robot; break;
                    case 2: channel = AnalysisChannel.Combined; break;
                    default: channel = AnalysisChannel.Clay; break;
                }

                SetStatus($"Analyzing ({channel})...");

                var found = HeatmapDisplay.Show(doc, channel, _lastGeometry, _lastResult,
                    _settings.Clay, _settings.Robot, _settings.Height);
                if (found == null)
                {
                    SetStatus("Analysis failed: the part could not be meshed");
                    return null;
                }

                SetStatus($"Analysis ({channel}) complete");
                if (found.TooSteep > 0)
                    _console.AddLine(found.DescribeTooSteep(_settings.Clay.MaxOverhangAngle),
                        CciConsole.LineKind.Warn);
                _node2.State = CciRailNode.NodeState.Done;
                return found;
            }
            catch (Exception ex)
            {
                SetStatus($"Analysis error: {ex.Message}");
                RhinoApp.WriteLine($"[CCL_Clay3DP] Analysis failed: {ex}");
                return null;
            }
        }

        private void OnSendToRoboDKClick(object sender, EventArgs e)
        {
            // Hard block: the most recent slice's toolpath exceeds the
            // configured build volume. Sending would crash the robot.
            // User must re-slice with the issue resolved (move part,
            // shrink build volume, lower shrinkage %, etc.).
            if (_lastSliceOutOfBounds)
            {
                ShowMessage(
                    "The last slice's toolpath extends past the build " +
                    "volume — sending it to RoboDK would crash the robot.\n\n" +
                    "Adjust the part position, build volume, or shrinkage % " +
                    "in Settings, then run Slice again.",
                    "Send blocked — toolpath out of bounds",
                    MessageBoxButtons.OK, MessageBoxType.Warning);
                SetStatus("Send to RoboDK blocked — toolpath out of bounds");
                return;
            }

            // Same for a toolpath that no longer matches the part or the
            // settings: the re-slice was refused, the part was edited in
            // Layer + Bracing mode, or the mode / preset was switched.
            if (_lastResult != null
                && (_partChangedSinceSlice
                    || _lastSliceSettingsKey != SlicingSettingsKey(_settings)))
            {
                string what = _partChangedSinceSlice ? "part" : "settings";
                ShowMessage(
                    $"The {what} changed after the last slice, so the toolpath " +
                    "is out of date.\n\nRun Slice again, then send it.",
                    "Send blocked — toolpath out of date",
                    MessageBoxButtons.OK, MessageBoxType.Warning);
                SetStatus($"Send to RoboDK blocked — {what} changed, slice again");
                return;
            }

            // Warn if a RoboDK session is already running. Each Send reloads
            // the station template from disk, discarding any manual edits the
            // user has made in RoboDK. Fail-safe: if we can't enumerate
            // processes, skip the check rather than block the send.
            if (IsRoboDKRunning() && !ConfirmReplaceRoboDKSession())
            {
                SetStatus("Send to RoboDK cancelled");
                return;
            }
            PerformSendToRoboDK();
        }

        // Print order is skirt → base (if any) → part. Concatenate into one
        // continuous frame stream so RoboDK traces it as a single curve: with
        // ApproachRetractAll=0 in the template that gives one approach at the
        // skirt's first point, then op-speed linear moves all the way to the
        // part's last point (no Z lifts, no extruder toggles between blocks),
        // then one retract. SkirtFrames and BaseFrames both carry YAxis=+Z so
        // the build plate stays flat under them even when followCurveNormal is
        // true for the part body.
        private static List<Plane> FramesInPrintOrder(SpiralResult result)
        {
            var frames = new List<Plane>();
            if (result.SkirtFrames != null) frames.AddRange(result.SkirtFrames);
            if (result.BaseFrames != null) frames.AddRange(result.BaseFrames);
            frames.AddRange(result.Frames);
            return frames;
        }

        private void PerformSendToRoboDK()
        {
            try
            {
                if (_lastResult == null || _lastResult.Frames.Count == 0)
                {
                    SetStatus("No slice data. Run Slice first.");
                    return;
                }

                SetStatus($"Serializing {_lastResult.Frames.Count} frames...");

                // Follow-curve-normal mode only applies to Spiral toolpaths;
                // Layer-mode frames are world-Z by construction anyway, but
                // we gate explicitly on SpiralSlice so the flag's intent is
                // unambiguous at the call site.
                bool followNormal = _settings.Helix.SpiralSlice
                    && _settings.Helix.SpiralFollowsCurveNormal;

                var combinedFrames = FramesInPrintOrder(_lastResult);

                string jsonPath = RoboDK.FrameSerializer.SerializeToFile(
                    combinedFrames, _settings.Robot,
                    _settings.Helix.LayerHeight, followNormal);

                // Said before sending, because the answer may come at once.
                SetStatus($"Sending {_lastResult.Frames.Count} targets. RoboDK is building the program...");
                RhinoApp.Wait();

                _node3.State = CciRailNode.NodeState.Active;
                int send = ++_sendCount;
                SendToRobot(jsonPath, result => OnSendFinished(send, result));

                // Clean up temp file
                try { System.IO.File.Delete(jsonPath); } catch { }

                _hasSentToRoboDK = true;
            }
            catch (Exception ex)
            {
                SetStatus($"RoboDK error: {ex.Message}");
                RhinoApp.WriteLine($"[CCL_Clay3DP] RoboDK failed: {ex}");
            }
        }

        // RoboDK has built the program, or failed to, possibly long after Send.
        private void OnSendFinished(int send, RoboDK.SendResult result)
        {
            if (IsDisposed || send != _sendCount) return; // sent again since
            if (result.ProgramReady)
            {
                _console.AddLine("RoboDK: the program is ready", CciConsole.LineKind.Success);
                _node3.State = CciRailNode.NodeState.Done;
                return;
            }
            _console.AddLine(result.Problem, CciConsole.LineKind.Warn);
            RhinoApp.WriteLine($"[CCL_Clay3DP] {result.Problem}");
            _node3.State = CciRailNode.NodeState.Active;
            ShowMessage(result.Problem, "CCL_Clay3DP — No complete program in RoboDK",
                MessageBoxButtons.OK, MessageBoxType.Warning);
        }

        // Tells the result of the latest send from those of earlier ones.
        private int _sendCount;

        // RoboDK holds a program from this session that the user has not yet
        // been told is out of date (see RegenerateAfterSettingsChange).
        private bool _hasSentToRoboDK = false;

        private bool ConfirmReplaceRoboDKSession()
        {
            var result = ShowMessage(
                "RoboDK appears to already be running.\n\n" +
                "Sending will reload the station template from disk, which " +
                "discards any manual changes you may have made in RoboDK " +
                "(renamed items, edited targets, new programs, etc.).\n\n" +
                "Continue and replace the current RoboDK session?",
                "CCL_Clay3DP — Replace RoboDK session?",
                MessageBoxButtons.YesNo,
                MessageBoxType.Warning,
                MessageBoxDefaultButton.No);
            return result == DialogResult.Yes;
        }

        /// <summary>
        /// The settings changed, but RoboDK still holds the program from the
        /// previous Send; the user must send again to refresh it.
        /// </summary>
        private void WarnRoboDKStaleAfterSettingsChange()
        {
            ShowMessage(
                "The settings changed, but RoboDK still holds the program " +
                "from your last Send.\n\n" +
                "Send to RoboDK again before you print.",
                "CCL_Clay3DP — RoboDK out of sync",
                MessageBoxButtons.OK,
                MessageBoxType.Warning);
        }

        private void RunLayerSlice(GeometrySelection selection)
        {
            try
            {
                double layerHeight = _settings.Helix.LayerHeight;

                var baseResult = BaseBuilder.BuildUnder(selection, _settings, out var part);

                SetStatus($"Layer slice: slicing at {layerHeight} mm...");
                RhinoApp.Wait();
                var contours = ContourSlicer.Slice(
                    part, layerHeight,
                    _settings.Height.HeightOffsetBottom,
                    _settings.Height.HeightOffsetTop);

                var doc = RhinoDoc.ActiveDoc;
                double spacing = _settings.Helix.FrameSpacingMm;
                var points = new List<Point3d>();

                if (!_settings.Helix.OuterWallBracing)
                {
                    ToolpathBaker.BakeLayerContours(doc, contours);
                    foreach (var c in contours)
                        LayerToolpath.AddCurvePoints(c, points, spacing);
                    FinishSlice(selection, LayerResult(points, contours), baseResult, contours[0]);
                    SetStatus(WithTranslationNote(
                        $"Layer slice complete: {contours.Count} contours"));
                    return;
                }

                // "French kiss" bead overlap (Issue #11): the bracing touches the
                // wall half a bead width inboard of the contour, so the bracing
                // bead's outer edge reaches the wall bead's centerline and the
                // two bond, instead of only meeting edge to edge.
                double wallOffset = ClayBeadGeometry.ComputeWidth(
                    _settings.Clay.BeadDiameter, layerHeight) * 0.5;
                List<SimpleZigzagResult> BuildBracing(
                    double inward, bool flip, Action<int, Exception> onSkipped = null) =>
                    ZigzagGenerator.BuildStack(
                        contours, _settings.Helix.BracingContactPoints,
                        _settings.Helix.SinusoidalBracing, inward, flip, wallOffset, onSkipped);

                // Show short arrows so the user can flip the side before
                // choosing the depth.
                const double previewArrowLength = 5.0;
                ToolpathBaker.BakePreviewArrows(doc, BuildBracing(previewArrowLength, false));
                RhinoApp.Wait();

                bool? side = AskBracingSide();
                if (side == null)
                {
                    SetStatus("Cancelled");
                    return;
                }
                bool flipInward = side.Value;

                if (flipInward)
                {
                    GeneratedLayers.ClearObjects(doc, GeneratedLayers.BracingVectors);
                    ToolpathBaker.BakePreviewArrows(doc, BuildBracing(previewArrowLength, true));
                    RhinoApp.Wait();
                }

                double? depth = AskBracingDepth();
                if (depth == null)
                {
                    SetStatus("Cancelled");
                    return;
                }
                double distance = depth.Value;

                // Clear preview arrows; BakeZigzagStack re-bakes them at the
                // real distance so the viz reflects the final offset.
                GeneratedLayers.ClearObjects(doc, GeneratedLayers.BracingVectors);

                SetStatus($"Layer slice + bracing: generating {contours.Count} layers...");
                RhinoApp.Wait();

                int skipped = 0;
                var layers = BuildBracing(distance, flipInward, (i, ex) =>
                {
                    skipped++;
                    RhinoApp.WriteLine(
                        $"[CCL_Clay3DP] Layer {i} bracing skipped: {ex.Message}");
                });

                if (layers.Count == 0)
                {
                    SetStatus(
                        $"Layer slice + bracing: no layers produced " +
                        $"({skipped} skipped). Check bracing offset vs. geometry.");
                    return;
                }

                ToolpathBaker.BakeZigzagStack(doc, layers, flipInward);

                // Print order per layer: wall, then bracing. The wall is always
                // the slice contour; flipping only moves the bracing to its
                // other side.
                var braced = new List<Curve>();
                foreach (var layer in layers)
                {
                    braced.Add(layer.Contour);
                    LayerToolpath.AddCurvePoints(layer.Contour, points, spacing);
                    LayerToolpath.AddCurvePoints(layer.Zigzag, points, spacing);
                }

                // The skirt follows the lowest contour even if that layer's
                // bracing was skipped (Issue #8).
                FinishSlice(selection, LayerResult(points, braced), baseResult, contours[0]);

                SetStatus(WithTranslationNote(
                    $"Layer slice + bracing complete: {layers.Count} layers" +
                    (skipped > 0 ? $", {skipped} skipped" : "")));
            }
            catch (Exception ex)
            {
                SetStatus($"Layer slice error: {ex.Message}");
                RhinoApp.WriteLine($"[CCL_Clay3DP] Layer slice failed: {ex}");
            }
        }

        private static SpiralResult LayerResult(List<Point3d> points, List<Curve> contours) =>
            new SpiralResult
            {
                ToolpathPoints = points,
                Frames = LayerToolpath.ComputeLayerFrames(points),
                Contours = contours,
                LayerCount = contours.Count,
            };

        private void OnPreviewClayModelClick(object sender, EventArgs e)
        {
            try
            {
                var doc = RhinoDoc.ActiveDoc;
                if (doc == null) { SetStatus("No active document"); return; }

                // Bead diameter comes from clay settings — not prompted.
                double diameter = _settings.Clay.BeadDiameter;
                if (diameter <= 0)
                {
                    SetStatus("Bead diameter must be > 0 in Clay settings");
                    return;
                }
                double layerHeight = _settings.Helix.LayerHeight;
                if (layerHeight <= 0)
                {
                    SetStatus("Layer height must be > 0 in Toolpath settings");
                    return;
                }
                // Same physical-feasibility gate as RunPipeline — preview
                // can be invoked on stale toolpath layers without re-
                // slicing, so we re-check here too.
                if (layerHeight > diameter + 1e-6)
                {
                    ShowMessage(
                        $"Layer height ({layerHeight:F2} mm) exceeds bead diameter " +
                        $"({diameter:F2} mm).\n\n" +
                        "Preview can't represent a bead that doesn't bond. Adjust " +
                        "either parameter in Settings, then re-slice and preview.",
                        "Layer height exceeds bead diameter",
                        MessageBoxButtons.OK, MessageBoxType.Warning);
                    SetStatus("Preview cancelled — layer height > bead diameter");
                    return;
                }

                // Cross-section dimensions. Layer height squashes the bead
                // vertically; mass / cross-section-area conservation gives
                // width via ClayBeadGeometry.ComputeWidth (single source
                // of truth shared with the Outer Wall Bracing kiss offset).
                double widthRadius  = ClayBeadGeometry.ComputeWidth(diameter, layerHeight) * 0.5;
                double heightRadius = layerHeight * 0.5;
                bool elliptical = ClayPreview.IsElliptical(widthRadius, heightRadius);

                var srcIndices = GeneratedLayers.FindExisting(doc, GeneratedLayers.Printed);
                if (srcIndices.Count == 0)
                {
                    SetStatus("No toolpath curves found — run Slice first");
                    return;
                }

                var curves = new List<Curve>();
                foreach (var obj in doc.Objects)
                {
                    if (obj == null || obj.IsDeleted) continue;
                    if (!srcIndices.Contains(obj.Attributes.LayerIndex)) continue;
                    if (obj.Geometry is Curve c) curves.Add(c);
                }

                if (curves.Count == 0)
                {
                    SetStatus("No toolpath curves to preview — run Slice first");
                    return;
                }

                // Warn before starting — generation can take a while on dense
                // stacks and users were getting spooked by the hang.
                string crossSectionMsg = elliptical
                    ? $"elliptical bead {widthRadius * 2.0:F2} × {heightRadius * 2.0:F2} mm " +
                      $"(area-conserved from {diameter:F2} mm round @ {layerHeight:F2} mm layer)"
                    : $"{diameter:F2} mm round bead";
                var confirm = ShowMessage(
                    $"About to build the clay model preview from {curves.Count} " +
                    $"toolpath curves at {crossSectionMsg}.\n\n" +
                    "This can take a few moments on dense geometry. Continue?",
                    "CCL_Clay3DP — Preview Clay Model",
                    MessageBoxButtons.YesNo,
                    MessageBoxType.Information,
                    MessageBoxDefaultButton.Yes);
                if (confirm != DialogResult.Yes)
                {
                    SetStatus("Preview cancelled");
                    return;
                }

                var (built, failed) = ClayPreview.Bake(
                    doc, curves, widthRadius, heightRadius, _settings.Clay.PresetName);
                SetStatus(
                    $"Clay model preview: {built}/{curves.Count} meshes" +
                    (failed > 0 ? $" ({failed} failed)" : ""));
            }
            catch (Exception ex)
            {
                Rhino.UI.StatusBar.HideProgressMeter();
                SetStatus($"Preview error: {ex.Message}");
                RhinoApp.WriteLine($"[CCL_Clay3DP] Preview Clay Model failed: {ex}");
            }
        }

        private void OnRunAllClick(object sender, EventArgs e)
        {
            // Only go on with the part picked just now. After a cancelled
            // pick or a refused slice, _lastResult may still hold the
            // previous part, which must not be sent.
            if (!PickAndSlice())
            {
                SetStatus("Run all stopped — nothing was sent to RoboDK");
                return;
            }

            var summary = PrintSummary.Create(
                _lastGeometry, _lastResult, FramesInPrintOrder(_lastResult),
                Analyze(), _settings);
            if (!ConfirmSend(summary))
            {
                SetStatus("Not sent — use Send to RoboDK when you are ready");
                return;
            }
            OnSendToRoboDKClick(sender, e);
        }

        // ---------------------------------------------------------------
        // Auto-rebuild when the source geometry is transformed in the
        // Rhino doc (move, scale, rotate, gumball drag, etc.).
        //
        // RhinoDoc.ReplaceRhinoObject fires synchronously on every
        // object modification, including all transforms. The handler
        // filters for our cached _lastRawGeometry.SourceObjectId and
        // kicks the debounce timer; the debounce coalesces a continuous
        // drag into a single rebuild on release. The suppress flag
        // ignores the event WE triggered ourselves via RunPipeline's
        // auto-translate (which would otherwise loop infinitely).
        //
        // Skip cases:
        //   - No cached geometry yet (user hasn't sliced once)
        //   - Layer + Bracing combo (interactive prompts make auto-
        //     rebuild on every drag intolerable — same fallback as the
        //     settings-change rebuild)
        // ---------------------------------------------------------------

        private void OnRhinoObjectReplaced(object sender, RhinoReplaceObjectEventArgs e)
        {
            if (_suppressGeometryChangeRebuild) return;
            if (_lastRawGeometry == null) return;
            if (_lastRawGeometry.SourceObjectId == Guid.Empty) return;
            if (e.ObjectId != _lastRawGeometry.SourceObjectId) return;

            _partChangedSinceSlice = true;

            // Restart the debounce. Any in-flight pending rebuild gets
            // pushed back another 500 ms — this is what coalesces a
            // continuous drag into one rebuild.
            _rebuildDebounce.Stop();
            _rebuildDebounce.Start();
        }

        private void OnRebuildDebounceElapsed(object sender, EventArgs e)
        {
            _rebuildDebounce.Stop();
            if (_slicing)
            {
                _rebuildDebounce.Start(); // try again when the slice is done
                return;
            }

            // Layer + Bracing combo prompts mid-slice; auto-rebuilding
            // on every geometry edit would spam those prompts. Same
            // fallback policy as the settings-change rebuild.
            bool layerBracing = !_settings.Helix.SpiralSlice
                && _settings.Helix.OuterWallBracing;
            if (layerBracing)
            {
                SetStatus("Geometry changed — click Slice to regenerate (Layer + Bracing needs interactive prompts)");
                return;
            }

            // Fetch the post-edit geometry from the doc. The user may
            // have deleted or replaced it with an unsupported type;
            // bail gracefully if we can't recover a usable selection.
            var doc = RhinoDoc.ActiveDoc;
            if (doc == null || _lastRawGeometry == null) return;
            var docObj = doc.Objects.Find(_lastRawGeometry.SourceObjectId);
            if (docObj == null || !docObj.IsValid)
            {
                // Object was deleted — clear the cache so we don't keep
                // listening to a phantom ID, and let the user click
                // Slice when they're ready with new geometry.
                _lastRawGeometry = null;
                SetStatus("Source geometry deleted — click Slice with new geometry");
                return;
            }

            var fresh = new GeometrySelection
            {
                SourceObjectId = _lastRawGeometry.SourceObjectId,
            };
            if (docObj.Geometry is Brep brep)
                fresh.Brep = brep.DuplicateBrep();
            else if (docObj.Geometry is Surface surf)
                fresh.Brep = surf.ToBrep();
            else if (docObj.Geometry is Mesh mesh)
                fresh.Mesh = mesh.DuplicateMesh();
            else
            {
                SetStatus("Source geometry replaced with unsupported type — click Slice with new geometry");
                return;
            }

            SetStatus("Geometry changed — regenerating...");
            RhinoApp.Wait();
            RunPipeline(fresh);
        }

        // ---------------------------------------------------------------
        // Everything below waits for the user or leaves Rhino. RhinoTests
        // overrides these to run the workflow unattended, without RoboDK.
        // ---------------------------------------------------------------

        protected virtual DialogResult ShowMessage(
            string text, string title, MessageBoxButtons buttons, MessageBoxType type,
            MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Default) =>
            MessageBox.Show(text, title, buttons, type, defaultButton);

        /// <summary>The part the user picks, or null when they cancel.</summary>
        protected virtual GeometrySelection PickPart() => GeometrySelector.Select();

        protected virtual bool ConfirmOversizedSlice(BuildVolumeCheck.Overflow overflow) =>
            BuildVolumeDialog.ConfirmSlice(overflow);

        protected virtual void NotifySendBlocked(BuildVolumeCheck.Overflow overflow) =>
            BuildVolumeDialog.NotifySendBlocked(overflow);

        protected virtual bool ConfirmSend(PrintSummary summary) =>
            PrintSummaryDialog.ConfirmSend(summary, _settings.Robot);

        /// <summary>True to flip the bracing side shown by the arrows; null
        /// when the user cancels.</summary>
        protected virtual bool? AskBracingSide()
        {
            bool flip = false;
            var answer = Rhino.Input.RhinoGet.GetBool(
                "Flip inward direction? (red arrows in viewport show current side)",
                true, "No", "Yes", ref flip);
            return answer == Rhino.Commands.Result.Success
                || answer == Rhino.Commands.Result.Nothing ? flip : (bool?)null;
        }

        /// <summary>Bracing depth in mm; null when the user cancels.</summary>
        protected virtual double? AskBracingDepth()
        {
            var number = new Rhino.Input.Custom.GetNumber();
            number.SetCommandPrompt("Inward offset distance (mm)");
            number.SetDefaultNumber(10.0);
            number.SetLowerLimit(0.01, false);
            return number.Get() == Rhino.Input.GetResult.Number
                ? number.Number() : (double?)null;
        }

        protected virtual bool IsRoboDKRunning()
        {
            try
            {
                return System.Diagnostics.Process
                    .GetProcessesByName("RoboDK").Length > 0;
            }
            catch
            {
                return false;
            }
        }

        protected virtual void SendToRobot(
            string framesJsonPath, Action<RoboDK.SendResult> finished) =>
            RoboDK.RoboDKSubprocess.SendFrames(framesJsonPath, _settings.Robot, finished);

        private void SetStatus(string message)
        {
            _console?.AddLine(message);
            RhinoApp.WriteLine($"[CCL_Clay3DP] {message}");
        }

        // Append the most recent slice's translation note to a status, then
        // consume it so it isn't repeated on later (non-slice) status lines.
        private string WithTranslationNote(string baseMsg)
        {
            string note = _lastTranslationNote;
            _lastTranslationNote = null;
            return string.IsNullOrEmpty(note) ? baseMsg : $"{baseMsg} — {note}";
        }

        private void SetDetail(int frames)
        {
            _console?.AddLine($"frames {frames}", CciConsole.LineKind.Success);
        }
    }
}
