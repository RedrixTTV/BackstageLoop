using System;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace BackstageLoop.Shell
{
    /// <summary>
    /// The app icon (Assets/app.ico) is built into the exe, so the portable exe and the installed one
    /// look the same with no files next to them.
    /// </summary>
    internal static class AppIcon
    {
        private const string ResourceName = "app.ico";

        private static Stream? Open() => Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);

        /// <summary>
        /// The hand-drawn small frame (16 px at 100% scaling, larger on high-DPI screens), so the
        /// notification-area icon stays crisp instead of being shrunk from 256 px.
        /// </summary>
        public static System.Drawing.Icon ForTray()
        {
            try
            {
                using var stream = Open();
                if (stream != null) return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
            }
            catch { /* fall through */ }
            var fromExe = Environment.ProcessPath != null ? System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath) : null;
            return fromExe ?? System.Drawing.SystemIcons.Application;
        }

        /// <summary>Every size in the .ico, for the window's title bar and taskbar button.</summary>
        public static ImageSource? ForWindow()
        {
            try
            {
                using var stream = Open();
                if (stream == null) return null;
                var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                return decoder.Frames.Count > 0 ? decoder.Frames[0] : null;
            }
            catch { return null; }
        }

        /// <summary>
        /// A copy of the icon on disk, for Windows' toast notifications (they take a file path).
        /// Kept in the settings folder and rewritten only when it is missing or out of date.
        /// </summary>
        public static string? FileForNotifications()
        {
            try
            {
                using var stream = Open();
                if (stream == null) return null;
                string path = Path.Combine(AppSettings.Folder, "app.ico");
                if (!File.Exists(path) || new FileInfo(path).Length != stream.Length)
                {
                    Directory.CreateDirectory(AppSettings.Folder);
                    using var file = File.Create(path);
                    stream.CopyTo(file);
                }
                return path;
            }
            catch { return null; }
        }
    }
}
