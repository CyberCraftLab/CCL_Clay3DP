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
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CCL_Clay3DP.Models;

namespace CCL_Clay3DP.RoboDK
{
    public static class RoboDKSubprocess
    {
        /// <summary>
        /// Send toolpath frames to RoboDK by running a Python 3 script
        /// via RoboDK's embedded Python interpreter.
        ///
        /// The script reads the frame JSON, connects to RoboDK, creates
        /// robot targets from each frame, and builds a program.
        ///
        /// Returns while RoboDK may still be working. <paramref name="finished"/>
        /// is called on the UI thread once the result is known.
        /// </summary>
        public static void SendFrames(
            string framesJsonPath, RobotSettings settings, Action<SendResult> finished)
        {
            string pythonExe = settings.RoboDKPythonExe;
            string apiPath = settings.RoboDKApiPath;

            if (!File.Exists(pythonExe))
                throw new Exception($"RoboDK Python not found at: {pythonExe}");
            if (!Directory.Exists(apiPath))
                throw new Exception($"RoboDK API not found at: {apiPath}");

            // Build the Python script
            string script = GenerateScript(framesJsonPath, apiPath, settings);

            // Use a unique suffix per run for both the script and log so a
            // previous subprocess that is still executing in the background
            // (e.g. finishing a RoboDK render) doesn't hold an exclusive
            // handle on the paths the new subprocess needs to write to.
            // Without this, cmd.exe's '> logPath' redirection fails fast
            // and we end up reporting an opaque file-lock IOException
            // instead of the real RoboDK error.
            string runStamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string scriptPath = Path.Combine(Path.GetTempPath(),
                $"ccl_clay3dp_send_{runStamp}.py");
            File.WriteAllText(scriptPath, script);

            // Don't launch RoboDK manually — Robolink() in the Python script
            // will connect to a running instance or start one automatically.

            // Redirect Python output to a log file so the process can run
            // independently without C# having to read its output stream.
            string logPath = Path.Combine(Path.GetTempPath(),
                $"ccl_clay3dp_{runStamp}.log");
            Rhino.RhinoApp.WriteLine($"[CCL_Clay3DP] RoboDK log: {logPath}");

            // cmd.exe handles the output redirection.
            var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c \"\"{pythonExe}\" \"{scriptPath}\" > \"{logPath}\" 2>&1\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            });

            // Loading the station and building the program can take a while;
            // report as soon as the result is in the log. If the script had to
            // start RoboDK, it keeps running until RoboDK is closed.
            var answered = Task.Run(() =>
            {
                while (!proc.WaitForExit(300)
                    && !SendResult.IsIn(ReadLogSafely(logPath))) { }
            });
            answered.ContinueWith(_ =>
            {
                int exitCode = proc.HasExited ? proc.ExitCode : 0;
                var result = SendResult.FromLog(exitCode, ReadLogSafely(logPath));
                proc.Dispose();
                Rhino.RhinoApp.InvokeOnUiThread(finished, result);
            });

            // The caller deletes the frames file next, so give the script
            // time to read it.
            answered.Wait(5000);

            // Don't delete scriptPath or logPath here — the Python process
            // may still be using them. Each run uses a unique timestamp in
            // the filename so old ones don't interfere.
        }

        // Open the log with shared read/write access so we can still read
        // even while the subprocess holds an exclusive write handle.
        private static string ReadLogSafely(string logPath)
        {
            if (!File.Exists(logPath)) return "(no log file)";
            try
            {
                using (var fs = new FileStream(logPath, FileMode.Open,
                    FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs))
                {
                    return sr.ReadToEnd();
                }
            }
            catch (Exception ex)
            {
                return $"(could not read log: {ex.Message})";
            }
        }

        // A JSON string is also a valid Python string literal.
        private static string PythonLiteral(string value) =>
            Newtonsoft.Json.JsonConvert.ToString(value ?? "");

        private static string GenerateScript(string framesJsonPath,
            string apiPath, RobotSettings settings)
        {
            // Every value from outside goes in as a complete Python string
            // literal, so quotes, backslashes or braces in a path or project
            // name can't break the script.
            string jsonPathLit = PythonLiteral(framesJsonPath);
            string apiPathLit = PythonLiteral(apiPath);
            string stationLit = PythonLiteral(settings.RoboDKStationTemplatePath);
            string projectLit = PythonLiteral(settings.RoboDKProjectName ?? "3DP");
            string robodkExeLit = PythonLiteral(settings.RoboDKExecutablePath);

            return $@"
import sys
import json
import traceback

# SendResult.cs reads this line. One write, so that RoboDK's own output
# can't end up in the middle of it.
def report(result):
    sys.stdout.write(f'\nRESULT {{result}}\n')
    sys.stdout.flush()

def report_error(kind, error, trace):
    traceback.print_exception(kind, error, trace)
    message = ' '.join(str(error).split())
    report(f'failed: {{kind.__name__}}: {{message}}')

sys.excepthook = report_error

sys.path.insert(0, {apiPathLit})
from robodk import robolink, robomath

# Load curve data (6xN format: x,y,z,nx,ny,nz)
with open({jsonPathLit}, 'r') as f:
    data = json.load(f)

project_name = {projectLit}
points_6xn = data['points']
feed_rate = data.get('feed_rate', 100.0)       # mm/s, operation speed
travel_speed = data.get('travel_speed', 100.0) # mm/s, approach/retract
spindle_speed = data.get('spindle_speed', 500.0)
nozzle_tool = data.get('nozzle_tool', 'T10')   # T10 / T11 / T12
layer_height = data.get('layer_height', 0.0)   # mm, for template name only

# The C# side prepends the skirt's frames to the part's frames so this
# single 'points' list carries skirt → part as one continuous curve
# (Issue #8 step 2). One approach at start, one retract at end, single
# linear move between skirt-end and part-start at operation speed.
print(f'Loaded {{len(points_6xn)}} points (skirt + part combined)')
print(f'  Operation speed: {{feed_rate}} mm/s')
print(f'  Travel speed: {{travel_speed}} mm/s')
print(f'  Spindle: S{{spindle_speed:.0f}}')
print(f'  Nozzle tool: {{nozzle_tool}}')
print(f'  Layer height: {{layer_height}} mm')

# Connect to running RoboDK or start one if needed
robodk_path = {robodkExeLit} or None
rdk = robolink.Robolink(robodk_path=robodk_path)
rdk.Render(False)  # disable rendering during import for speed
print('Connected to RoboDK')

# Close any existing station and load our template fresh.
# If RoboDK was left open by a previous Send and the user (or our own
# prior run) modified items, CloseStation() would normally show a
# 'Save changes?' modal that blocks this API call indefinitely. Mark
# the station as saved first so the close is silent — the Rhino-side
# UI has already confirmed with the user that discarding is OK.
station_path = {stationLit}
if station_path:
    try:
        rdk.setParam('Unsaved', '0')
    except Exception as _e:
        print(f'Note: could not clear Unsaved flag ({{_e}}); CloseStation may prompt')
    rdk.CloseStation()
    rdk.AddFile(station_path)
    print(f'Loaded station: {{station_path}}')

    # DIAGNOSTIC: list all machining items + programs the loaded station
    # already contains. If any of these have invalid curve references
    # baked in (e.g., the user accidentally hit Save in RoboDK with a
    # renamed template), they are a likely source of Invalid-input
    # popups during AddFile.
    try:
        existing_machining = rdk.ItemList(robolink.ITEM_TYPE_MACHINING, False)
        existing_programs = rdk.ItemList(robolink.ITEM_TYPE_PROGRAM, False)
        if existing_machining:
            print(f'  Pre-existing machining items: {{[m.Name() for m in existing_machining]}}')
        if existing_programs:
            print(f'  Pre-existing programs: {{[p.Name() for p in existing_programs]}}')
    except Exception as _e:
        print(f'  (could not enumerate pre-existing items: {{_e}})')

# Find specific station items by name
robot = rdk.Item('KUKA KR 10 R1100-2', robolink.ITEM_TYPE_ROBOT)
if not robot.Valid():
    # Fallback: pick any robot
    robot = rdk.Item('', robolink.ITEM_TYPE_ROBOT)
if not robot.Valid():
    raise RuntimeError('No robot found in the station')
print(f'Using robot: {{robot.Name()}}')

# Tool = BasePlate02 (the build plate attached to the robot)
tool = rdk.Item('BasePlate02', robolink.ITEM_TYPE_TOOL)
if not tool.Valid():
    tool = robot.getLink(robolink.ITEM_TYPE_TOOL)
if tool.Valid():
    print(f'Using tool: {{tool.Name()}}')
else:
    print('Warning: tool BasePlate02 not found')

# Reference frame = selected nozzle tool (T10/T11/T12 from plugin settings)
ref_frame = rdk.Item(nozzle_tool, robolink.ITEM_TYPE_FRAME)
if not ref_frame.Valid():
    ref_frame = robot.Parent()
    print(f'Warning: {{nozzle_tool}} not found, using {{ref_frame.Name()}}')
else:
    print(f'Using reference frame: {{ref_frame.Name()}}')

# --- Step 1: Add the combined skirt+spiral as a curve object ---
curve_name = f'{{project_name}}_SpiralCurve'

# Remove old curve if it exists
old_curve = rdk.Item(curve_name, robolink.ITEM_TYPE_OBJECT)
if old_curve.Valid():
    old_curve.Delete()

# Add curve with normals (no projection — our normals are already correct)
curve_object = rdk.AddCurve(points_6xn, reference_object=0,
                            add_to_ref=False,
                            projection_type=robolink.PROJECTION_NONE)
curve_object.setName(curve_name)
# Place curve under BasePlate02 in the station tree
if tool.Valid():
    curve_object.setParent(tool)
    print(f'Placed curve under: {{tool.Name()}}')
else:
    curve_object.setParent(ref_frame)
print(f'Added curve: {{curve_name}} ({{len(points_6xn)}} points)')

# --- Step 2: Use the pre-configured machining template from the station ---
# The station must contain a machining project with all the correct
# settings (approach/retract speed, spindle S500, post processor, Robot
# Holds Workpiece, reference frame, tool, etc.). Originally named
# '3DP_Template'; if the user accidentally hit Save in RoboDK after a
# previous run we may instead find the renamed-from-last-run name
# (e.g. '3DP_T10_F50_S150_LH2'). Try the canonical name first, then
# fall back to any machining item whose name matches the project
# prefix.
template = rdk.Item('3DP_Template', robolink.ITEM_TYPE_MACHINING)
if not template.Valid():
    _all_machining = rdk.ItemList(robolink.ITEM_TYPE_MACHINING, False) or []
    for _m in _all_machining:
        _nm = _m.Name()
        if _nm == project_name or _nm.startswith(f'{{project_name}}_'):
            template = _m
            print(f'Note: 3DP_Template not found; reusing renamed template {{_nm}}')
            break

if not template.Valid():
    raise RuntimeError(
        '3DP_Template machining project not found in station. '
        'Create one in 3DP_v0.4.rdk with the correct settings '
        '(approach speed, retract speed, spindle S500, Robot Holds Workpiece).')

print(f'Found template: {{template.Name()}}')

# Rename the template to encode the run's feed/spindle/nozzle settings,
# e.g. '3DP_T11_F50_S500'. The rename is in-memory only — the next run
# reloads the station fresh via CloseStation/AddFile, so the
# on-disk name '3DP_Template' is preserved (provided the user does not
# hit Save in RoboDK).
new_template_name = f'{{project_name}}_{{nozzle_tool}}_F{{feed_rate:.0f}}_S{{spindle_speed:.0f}}_LH{{layer_height:g}}'

# Guard: if an item with the target name already exists (from a stale
# prior run where the station wasn't reloaded, or from the user having
# saved a renamed template + program into the .rdk file), delete it
# first so we don't end up with two station items sharing the same
# name — RoboDK allows name duplicates and Item() lookups on that
# name become non-deterministic, which would silently break a later
# Send. CRUCIAL: never delete the template item itself — if the user
# saved the station with the template renamed to something matching
# new_template_name, our chosen template IS the stale item. Compare
# by RoboDK's internal item handle (.item) to skip it.
for stale_type in (robolink.ITEM_TYPE_MACHINING, robolink.ITEM_TYPE_PROGRAM):
    for _it in (rdk.ItemList(stale_type, False) or []):
        if _it.Name() != new_template_name:
            continue
        if _it.item == template.item:
            continue  # don't nuke our own template
        print(f'Removing stale item with target name: {{_it.Name()}}')
        _it.Delete()

template.setName(new_template_name)
print(f'Renamed template: {{new_template_name}}')

# Update the template's reference frame to the selected nozzle tool
template.setPoseFrame(ref_frame)
print(f'Template reference frame set to: {{ref_frame.Name()}}')

# Update the template's tool
if tool.Valid():
    template.setPoseTool(tool)

# --- Step 3: Configure the template, then bind the curve ---
# Order matters: per RoboDK's own Edit_Machining_Settings.py macro, the
# Machining + ProgEvents params are set BEFORE the curve binding, and
# setMachiningParameters is called WITHOUT the 'No_Update' flag. That
# combined call writes the curve reference into the project's UI
# Select-curve dropdown AND triggers the path solve in one step. With
# 'No_Update' the project would generate a valid program but its UI
# binding never registered — leaving a red-X Curve-Follow item that
# made RoboDK pop the 'Select an APT file, curve or points: Invalid
# input' dialog every send.
_parent_name = curve_object.Parent().Name() if curve_object.Parent().Valid() else '(none)'
print(f'  curve_object valid before binding: {{curve_object.Valid()}}, '
      f'name: {{curve_object.Name()}}, parent: {{_parent_name}}')

# Set machining parameters via the 'Machining' param dict FIRST.
# Ref: C:/RoboDK/Library/Macros/Edit_Machining_Settings.py
# - ApproachRetractAll=0 → uncheck 'Approach/Retract each curve'.
#   With the concatenated skirt+part curve this means: ONE approach
#   at the very start (to the skirt's first point), continuous trace
#   through skirt and into the part, ONE retract at the very end
#   (from the part's last point). The skirt to part transition is a
#   single linear move at operation speed — for clay 3DP this leaves
#   a thin connecting drag from skirt-end to part-start, which is
#   fine since both sit on the build plate at Z=0.
#   (Per Issue #8 step 2 user spec: approach to skirt yes; no retract
#   between skirt and part; no approach to part; retract at end as
#   always.)
# - SpeedOperation       → Operation speed (mm/s)
# - SpeedRapid           → Approach/retract speed (mm/s), default 1000
template.setParam('Machining', {{
    'ApproachRetractAll': 0,          # uncheck ""Approach/Retract each curve""
    'SpeedOperation': feed_rate,      # operation speed from plugin settings
    'SpeedRapid': travel_speed,       # approach/retract speed from plugin settings
    'RapidApproachRetract': 1,        # approach/retract as MoveJ (joint) not MoveL
}})
print(f'Machining: SpeedOp={{feed_rate}} SpeedRapid={{travel_speed}} RapidApproachRetract=1 ApproachRetractAll=0')

# Program events: inject spindle on/off around the curve follow
# CallPathStart fires between approach and first curve point
# CallPathFinish fires between last curve point and retract
template.setParam('ProgEvents', {{
    'CallPathStart': f'S{{spindle_speed:.0f}}',
    'CallPathStartOn': 1,
    'CallPathFinish': 'S1',
    'CallPathFinishOn': 1,
    'Rounding': 0,       # blending radius (zone data) = 0
    'RoundingOn': 0,     # disable rounding so post's setZoneData is not called
}})
print(f'ProgEvents: start=S{{spindle_speed:.0f}} finish=S1 rounding=off')

# Now bind the curve and solve in one call (no 'No_Update' flag).
print('  About to call setMachiningParameters (with auto-update) ...')
prog, status = template.setMachiningParameters('', curve_object)
_prog_state = prog.Valid() if prog is not None else 'None'
print(f'  setMachiningParameters returned status={{status}}, prog valid: {{_prog_state}}')

# Rename the generated program to match the renamed template so the
# RoboDK tree clearly identifies which run produced which program.
if prog is not None and prog.Valid():
    prog.setName(new_template_name)
    print(f'Renamed program: {{new_template_name}}')

rdk.Render(True)

# The status is 1.0 when the robot can follow the whole path and negative
# when it can't. RoboDK may then still create a program that stops partway.
print(f'Status: {{status}}')
if prog is None or not prog.Valid():
    report('no program')
elif status < 1.0:
    report('incomplete')
else:
    report('ready')
";
        }
    }
}
