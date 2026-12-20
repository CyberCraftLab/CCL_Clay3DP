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
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CCL_Clay3DP.Analysis;
using CCL_Clay3DP.Core;
using CCL_Clay3DP.Models;
using CCL_Clay3DP.UI;
using Eto.Forms;

namespace CCL_Clay3DP.RhinoTests
{
    /// <summary>
    /// The real panel, with the user's answers prepared in advance and a Send
    /// that only counts. It never starts or contacts RoboDK.
    ///
    /// New questions in the panel must go through its overridable methods: a
    /// hidden Rhino answers a plain MessageBox with OK without telling anyone.
    /// </summary>
    internal class TestPanel : CCL_Clay3DPPanel
    {
        // ---- the user's answers ----
        public GeometrySelection Pick;
        public bool Yes = true;          // to every yes/no question
        public bool SendSummary = true;  // Send or Close in the Run all summary
        public bool SliceOversized = true;
        public bool? FlipBracing = false;
        public double? BracingDepth = 7;

        // ---- what happened ----
        public readonly List<string> Messages = new List<string>(); // titles
        public int Sent;
        public string SentFrames;        // the file RoboDK would have read
        public PrintSummary Summary;     // null when none was shown

        protected override DialogResult ShowMessage(
            string text, string title, MessageBoxButtons buttons, MessageBoxType type,
            MessageBoxDefaultButton defaultButton)
        {
            Messages.Add(title);
            return buttons == MessageBoxButtons.YesNo
                ? Yes ? DialogResult.Yes : DialogResult.No
                : DialogResult.Ok;
        }

        protected override GeometrySelection PickPart() => Pick;

        protected override bool ConfirmOversizedSlice(BuildVolumeCheck.Overflow overflow)
        {
            Messages.Add("Part larger than the build volume");
            return SliceOversized;
        }

        protected override void NotifySendBlocked(BuildVolumeCheck.Overflow overflow) =>
            Messages.Add("Toolpath larger than the build volume");

        protected override bool ConfirmSend(PrintSummary summary)
        {
            Summary = summary;
            return SendSummary;
        }

        protected override bool? AskBracingSide() => FlipBracing;
        protected override double? AskBracingDepth() => BracingDepth;
        protected override bool IsRoboDKRunning() => false;

        /// <summary>Calls back like RoboDK does when it is done.</summary>
        public Action<RoboDK.SendResult> Answer;

        protected override void SendToRobot(
            string framesJsonPath, Action<RoboDK.SendResult> finished)
        {
            Answer = finished;
            Sent++;
            SentFrames = File.ReadAllText(framesJsonPath);
        }

        // ---- the panel's private parts ----
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private static FieldInfo Field(string name) =>
            typeof(CCL_Clay3DPPanel).GetField(name, Private)
            ?? throw new MissingFieldException($"The panel no longer has {name}; adapt TestPanel.");

        private object Call(string name, params object[] args)
        {
            var method = typeof(CCL_Clay3DPPanel).GetMethod(name, Private)
                ?? throw new MissingMethodException($"The panel no longer has {name}; adapt TestPanel.");
            return method.Invoke(this, args);
        }

        public T Get<T>(string field) => (T)Field(field).GetValue(this);
        public void Set(string field, object value) => Field(field).SetValue(this, value);

        public PipelineSettings Settings
        {
            get => Get<PipelineSettings>("_settings");
            set { Set("_settings", value); Call("RefreshFromSettings"); }
        }

        public SpiralResult Result => Get<SpiralResult>("_lastResult");
        public GeometrySelection SlicedPart => Get<GeometrySelection>("_lastRawGeometry");

        public bool Slice(GeometrySelection part) => (bool)Call("RunPipeline", part);
        public void Analyze() => Click("OnAnalyzeClick");
        public void PreviewClay() => Click("OnPreviewClayModelClick");
        public void RunAll() => Click("OnRunAllClick");
        public void PartEditSettled() => Click("OnRebuildDebounceElapsed");

        /// <summary>Click Send; true when frames would have gone to RoboDK.</summary>
        public bool Send()
        {
            int before = Sent;
            Click("OnSendToRoboDKClick");
            return Sent == before + 1;
        }

        private void Click(string handler) => Call(handler, this, EventArgs.Empty);

        public string[] Status
        {
            get
            {
                var lines = (IEnumerable)Read(Get<object>("_console"), "_lines");
                return lines.Cast<object>().Select(l => (string)Read(l, "Text")).ToArray();
            }
        }

        public string LastStatus => Status.LastOrDefault();

        internal static object Read(object owner, string name)
        {
            const BindingFlags any = Private | BindingFlags.Public;
            var type = owner.GetType();
            return type.GetField(name, any)?.GetValue(owner)
                ?? type.GetProperty(name, any)?.GetValue(owner);
        }
    }
}
