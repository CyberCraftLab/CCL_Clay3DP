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
using System.IO;
using Newtonsoft.Json;
using CCL_Clay3DP.Models;

namespace CCL_Clay3DP.Settings
{
    public static class SettingsManager
    {
        // Current settings location — CCL_Clay3DP after the 2026-04 rename
        private static readonly string AppDataRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "McNeel", "Rhinoceros", "8.0", "Plug-ins");

        private static readonly string ConfigDir = Path.Combine(AppDataRoot, "CCL_Clay3DP");
        private static readonly string ConfigFile = Path.Combine(ConfigDir, "settings.json");

        // Legacy settings location from before the rename — migrated on first load
        private static readonly string LegacyConfigDir = Path.Combine(AppDataRoot, "Auto3DPipeline");
        private static readonly string LegacyConfigFile = Path.Combine(LegacyConfigDir, "settings.json");

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
        };

        /// <summary>Why the last <see cref="Load"/> had to fall back to the
        /// default settings, for showing to the user; null when it didn't.</summary>
        public static string LoadProblem { get; private set; }

        /// <summary>False on a fresh install, before the first save.</summary>
        public static bool HasSavedSettings => File.Exists(ConfigFile);

        public static PipelineSettings Load()
        {
            // Migrate legacy settings on first load after rename
            MigrateLegacySettingsIfNeeded();

            // Note on field renames: Newtonsoft drops unknown JSON keys
            // silently on deserialize, so legacy fields removed from the
            // model (e.g. HelixParameters.FramesPerLayer in Issue #22)
            // just disappear and the new field gets its default. We do
            // not try to convert old counts to FrameSpacingMm because the
            // mapping depends on per-part perimeter — defaulting is the
            // honest behavior.

            LoadProblem = null;
            if (!File.Exists(ConfigFile))
                return new PipelineSettings();

            try
            {
                return LoadFrom(ConfigFile);
            }
            catch (Exception ex)
            {
                // The file stays as it is; Save sets it aside.
                LoadProblem =
                    "Your saved settings could not be read, so the default " +
                    $"settings are in use.\n\nFile: {ConfigFile}\n" +
                    $"Reason: {ex.Message}\n\n" +
                    "If you save the settings now, the old file is kept next " +
                    "to the new one as settings.unreadable-<date>.json.";
                return new PipelineSettings();
            }
        }

        // Throws on IO errors, so the caller can tell the user that nothing
        // was saved.
        public static void Save(PipelineSettings settings)
        {
            if (!Directory.Exists(ConfigDir))
                Directory.CreateDirectory(ConfigDir);

            // Never overwrite settings that could not be read: they may be
            // fine (file briefly locked) or repairable by hand.
            if (LoadProblem != null && File.Exists(ConfigFile))
            {
                File.Move(ConfigFile, Path.Combine(ConfigDir,
                    $"settings.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}.json"));
            }

            SaveTo(settings, ConfigFile);
            LoadProblem = null;
        }

        // Read settings from an arbitrary path. Throws on IO or parse
        // errors so callers can surface a meaningful message to the user.
        public static PipelineSettings LoadFrom(string path)
        {
            string json = File.ReadAllText(path);
            return JsonConvert.DeserializeObject<PipelineSettings>(json, JsonSettings)
                ?? throw new InvalidDataException("The file contains no settings.");
        }

        /// <summary>An independent copy, so edits can be thrown away.</summary>
        public static PipelineSettings Copy(PipelineSettings settings) =>
            JsonConvert.DeserializeObject<PipelineSettings>(
                JsonConvert.SerializeObject(settings, JsonSettings), JsonSettings);

        // Write settings to an arbitrary path. Caller is responsible for
        // ensuring the destination directory exists. Used by the Export
        // button in SettingsDialog; does not touch the global config.
        public static void SaveTo(PipelineSettings settings, string path)
        {
            string json = JsonConvert.SerializeObject(settings, JsonSettings);
            File.WriteAllText(path, json);
        }

        /// <summary>
        /// If the user has settings from the old Auto3DPipeline plugin and
        /// no settings yet at the new CCL_Clay3DP location, copy them over
        /// so their configuration is preserved.
        /// </summary>
        private static void MigrateLegacySettingsIfNeeded()
        {
            if (File.Exists(ConfigFile))
                return; // already migrated or has fresh settings
            if (!File.Exists(LegacyConfigFile))
                return; // no legacy settings to migrate

            try
            {
                if (!Directory.Exists(ConfigDir))
                    Directory.CreateDirectory(ConfigDir);
                File.Copy(LegacyConfigFile, ConfigFile, overwrite: false);
            }
            catch
            {
                // If migration fails for any reason, we fall back to defaults —
                // no data loss since the legacy file is still on disk.
            }
        }
    }
}
