using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace BackstageLoop
{
    /// <summary>
    /// Runs at every start (it is quick and does nothing once there is nothing left to tidy).
    /// <list type="bullet">
    /// <item>Moves settings saved by older versions into %LocalAppData%\BackstageLoop\settings.json: from
    /// Creative Stage Arc (this app's name up to 1.3.0, in %LocalAppData%\CreativeStageArc) and from its
    /// 1.0.x location in %AppData%. If several old copies exist, the most recently saved one wins.</item>
    /// <item>Deletes what Creative Stage Arc left behind: its WebView2 browser cache (1.0.x), its old settings
    /// folder once empty, the app ID it registered for notifications, and the native-library folders
    /// single-file builds unpack to %TEMP%\.net.</item>
    /// </list>
    /// Anything it does is written to migration.log next to the settings.
    /// </summary>
    internal static class SettingsMigration
    {
        private const string AppFolder = "BackstageLoop";
        /// <summary>Folder name Creative Stage Arc used.</summary>
        private const string OldFolder = "CreativeStageArc";

        public static void Run()
        {
            var log = new List<string>();
            try { MigrateSettings(log); } catch (Exception ex) { log.Add("Settings move failed: " + ex.Message); }
            try { RemoveOldAppLeftovers(log); } catch (Exception ex) { log.Add("Cleanup failed: " + ex.Message); }
            try { RemoveOldExtractionFolders(log); } catch { /* best effort */ }
            WriteLog(log);
        }

        private static string Roaming => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        private static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static string CommonData => Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

        /// <summary>Places older versions (or hand-made portable setups) may have kept settings.json.</summary>
        private static IEnumerable<string> LegacySettingsFiles()
        {
            yield return Path.Combine(Local, OldFolder, "settings.json");                // Creative Stage Arc 1.2.0 - 1.3.0
            yield return Path.Combine(Roaming, OldFolder, "settings.json");              // Creative Stage Arc 1.0.0 - 1.0.1
            yield return Path.Combine(Roaming, "Creative Stage Arc", "settings.json");
            yield return Path.Combine(Local, "Creative Stage Arc", "settings.json");
            yield return Path.Combine(CommonData, OldFolder, "settings.json");
            yield return Path.Combine(Roaming, AppFolder, "settings.json");
            yield return Path.Combine(AppContext.BaseDirectory, "settings.json");        // next to the exe
        }

        private static void MigrateSettings(List<string> log)
        {
            string target = AppSettings.FilePath;
            Directory.CreateDirectory(AppSettings.Folder);

            foreach (string legacy in LegacySettingsFiles().Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(legacy) || SamePath(legacy, target)) continue;

                bool legacyIsNewer = !File.Exists(target)
                                     || File.GetLastWriteTimeUtc(legacy) > File.GetLastWriteTimeUtc(target);
                if (legacyIsNewer && IsReadable(legacy))
                {
                    string temp = target + ".tmp";
                    File.Copy(legacy, temp, true);  // keeps the old file's save time, so the newest copy wins
                    File.Move(temp, target, true);
                    log.Add($"Moved settings from {legacy} to {target}");
                }

                // Once the new file is good, the old copy is only a leftover.
                if (File.Exists(target) && IsReadable(target) && TryDeleteFile(legacy))
                {
                    log.Add($"Removed old settings file {legacy}");
                    TryDeleteEmptyFolder(Path.GetDirectoryName(legacy), log);
                }
            }
        }

        private static void RemoveOldAppLeftovers(List<string> log)
        {
            string[] folders =
            {
                Path.Combine(Roaming, OldFolder, "WebView2"),   // Creative Stage Arc 1.0.x WebView2 user data
                Path.Combine(Local, OldFolder, "WebView2"),
                Path.Combine(AppContext.BaseDirectory, "CreativeStageArc.exe.WebView2"),
                Path.Combine(AppContext.BaseDirectory, "wwwroot")
            };
            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                try
                {
                    Directory.Delete(folder, true);
                    log.Add($"Removed {folder}");
                }
                catch (Exception ex)
                {
                    // Program Files needs admin rights; the installer removes those, so don't log them every start.
                    if (!folder.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase))
                        log.Add($"Could not remove {folder}: {ex.Message}");
                }
            }

            // Creative Stage Arc's settings folder, once its settings have moved: only its own log, icon copy and
            // half-written temp file can be left, so those go and then the folder.
            string oldLocal = Path.Combine(Local, OldFolder);
            if (Directory.Exists(oldLocal) && !File.Exists(Path.Combine(oldLocal, "settings.json")))
            {
                foreach (string leftover in new[] { "migration.log", "app.ico", "settings.json.tmp" })
                    TryDeleteFile(Path.Combine(oldLocal, leftover));
                TryDeleteEmptyFolder(oldLocal, log);
            }
            TryDeleteEmptyFolder(Path.Combine(Roaming, OldFolder), log);

            // The app ID Creative Stage Arc registered so Windows would show its notifications.
            try
            {
                using var classes = Registry.CurrentUser.OpenSubKey(@"Software\Classes\AppUserModelId", true);
                if (classes?.OpenSubKey(OldFolder) != null)
                {
                    classes.DeleteSubKeyTree(OldFolder, false);
                    log.Add(@"Removed the old notification app ID HKCU\Software\Classes\AppUserModelId\" + OldFolder);
                }
            }
            catch { /* not fatal */ }
        }

        /// <summary>
        /// A single-file build unpacks its native DLLs to %TEMP%\.net\&lt;app&gt;\&lt;id&gt;, and each version gets a
        /// new folder that is never cleaned up. Removes Creative Stage Arc's (unless it is still running) and all
        /// of this app's except the one this copy is using.
        /// </summary>
        private static void RemoveOldExtractionFolders(List<string> log)
        {
            string netRoot = Path.Combine(Path.GetTempPath(), ".net");

            string oldRoot = Path.Combine(netRoot, OldFolder);
            if (Directory.Exists(oldRoot) && Process.GetProcessesByName(OldFolder).Length == 0)
            {
                try
                {
                    Directory.Delete(oldRoot, true);
                    log.Add($"Removed Creative Stage Arc's unpacked files {oldRoot}");
                }
                catch { /* in use */ }
            }

            string root = Path.Combine(netRoot, AppFolder);
            if (!Directory.Exists(root)) return;

            string? current = null;
            using var process = Process.GetCurrentProcess();
            foreach (ProcessModule module in process.Modules)
            {
                string? file = module.FileName;
                if (file != null && file.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    string rest = file.Substring(root.Length + 1);
                    int slash = rest.IndexOf(Path.DirectorySeparatorChar);
                    if (slash > 0) current = Path.Combine(root, rest.Substring(0, slash));
                    break;
                }
            }
            // Not running from an extracted bundle (or can't tell): leave everything alone.
            if (current == null) return;

            foreach (string dir in Directory.GetDirectories(root))
            {
                if (SamePath(dir, current)) continue;
                try
                {
                    Directory.Delete(dir, true);
                    log.Add($"Removed old unpacked files {dir}");
                }
                catch { /* another copy may be using it */ }
            }
        }

        private static bool IsReadable(string path)
        {
            try { return AppSettings.Parse(File.ReadAllText(path)) != null; }
            catch { return false; }
        }

        private static bool TryDeleteFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return false;
                File.Delete(path);
                return true;
            }
            catch { return false; }
        }

        private static void TryDeleteEmptyFolder(string? folder, List<string> log)
        {
            try
            {
                if (folder != null && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()
                    && !SamePath(folder, AppSettings.Folder) && !SamePath(folder, AppContext.BaseDirectory))
                {
                    Directory.Delete(folder);
                    log.Add($"Removed empty folder {folder}");
                }
            }
            catch { /* not empty or in use */ }
        }

        private static bool SamePath(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar),
                          Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar),
                          StringComparison.OrdinalIgnoreCase);

        private static void WriteLog(List<string> log)
        {
            if (log.Count == 0) return;
            try
            {
                Directory.CreateDirectory(AppSettings.Folder);
                string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                File.AppendAllLines(Path.Combine(AppSettings.Folder, "migration.log"),
                    log.Select(line => $"{stamp}  v{MainWindow.AppVersion}  {line}"));
            }
            catch { /* not fatal */ }
        }
    }
}
