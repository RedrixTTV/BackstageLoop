using System;
using System.IO;
using System.Text.Json;

namespace BackstageLoop
{
    public static class OutputModes
    {
        public const string Headset = "Headset";
        public const string Both = "Both";
        public const string Soundbar = "Soundbar";

        public static bool IsValid(string? mode) => mode == Headset || mode == Both || mode == Soundbar;
    }

    /// <summary>
    /// Saved per Windows user to %LocalAppData%\BackstageLoop\settings.json.
    /// (Local, not Roaming: the saved device IDs only mean something on this PC.)
    /// Creative Stage Arc (this app's old name) used %LocalAppData%\CreativeStageArc, and before its 1.2.0
    /// %AppData%\CreativeStageArc; <see cref="SettingsMigration"/> moves both.
    /// </summary>
    public sealed class AppSettings
    {
        public static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BackstageLoop");

        internal static string FilePath => Path.Combine(Folder, "settings.json");

        /// <summary>Device to copy from. "default" follows the Windows default output.</summary>
        public string? SourceId { get; set; } = Audio.DeviceService.DefaultSourceId;

        /// <summary>Device to copy to (the soundbar). Null means auto-detect a soundbar by its name.</summary>
        public string? TargetId { get; set; }

        /// <summary>"Headset" (mirror off), "Both", or "Soundbar" (mirror on + headset muted).</summary>
        public string OutputMode { get; set; } = OutputModes.Both;

        /// <summary>Device this app muted, so it can always be unmuted again (even after a crash).</summary>
        public string? MutedDeviceId { get; set; }

        [System.Text.Json.Serialization.JsonIgnore]
        public bool MirrorEnabled => OutputMode != OutputModes.Headset;
        public float Volume { get; set; } = 1f;
        public bool Muted { get; set; }

        public bool EqEnabled { get; set; } = true;
        public float[] EqGains { get; set; } = new float[10];
        public string EqPreset { get; set; } = "Flat";

        /// <summary>Extra buffer for the soundbar stream, in milliseconds.</summary>
        public int LatencyMs { get; set; } = 40;

        public bool CloseToTray { get; set; } = true;
        public bool StartMinimized { get; set; }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var loaded = Parse(File.ReadAllText(FilePath));
                    if (loaded != null) return loaded;
                }
            }
            catch { /* corrupt file: fall back to defaults */ }
            return new AppSettings();
        }

        /// <summary>Reads settings JSON (current or older format) and repairs out-of-range values. Null if unreadable.</summary>
        internal static AppSettings? Parse(string json)
        {
            var loaded = JsonSerializer.Deserialize<AppSettings>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
            if (loaded == null) return null;
            if (loaded.EqGains == null || loaded.EqGains.Length != 10) loaded.EqGains = new float[10];
            loaded.LatencyMs = Math.Clamp(loaded.LatencyMs, 20, 200);
            loaded.Volume = Math.Clamp(loaded.Volume, 0f, 1f);
            if (!OutputModes.IsValid(loaded.OutputMode)) loaded.OutputMode = OutputModes.Both;
            if (string.IsNullOrEmpty(loaded.EqPreset)) loaded.EqPreset = "Custom";
            return loaded;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                // Write to a temporary file first, so a crash or power cut mid-save can't leave a broken settings file.
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(temp, FilePath, true);
            }
            catch { /* not fatal */ }
        }
    }
}
