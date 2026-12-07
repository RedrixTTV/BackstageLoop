using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace BackstageLoop.Shell
{
    internal static class DarkTitleBar
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_CAPTION_COLOR = 35;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public static void Apply(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            int on = 1;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
            int caption = 0x00202020; // COLORREF (BGR) matching the app background; Windows 11 only
            DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref caption, sizeof(int));
        }
    }

    internal static class StartupRegistration
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "BackstageLoop";
        /// <summary>The value this app used when it was called Creative Stage Arc (up to 1.3.0).</summary>
        private const string OldValueName = "CreativeStageArc";

        public static bool IsEnabled()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) != null;
        }

        public static void Set(bool enabled)
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled) key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
            else key.DeleteValue(ValueName, false);
        }

        /// <summary>
        /// Carries "Start with Windows" over from Creative Stage Arc (its Run value is replaced by this app's),
        /// and if the entry points at an exe that no longer exists (an older install in another folder),
        /// points it at this one.
        /// </summary>
        public static void Repair()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
                if (key == null || Environment.ProcessPath == null) return;

                if (key.GetValue(OldValueName) != null)
                {
                    key.DeleteValue(OldValueName, false);
                    key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
                    return;
                }

                if (key.GetValue(ValueName) is not string command) return;

                string path = command.Trim();
                if (path.StartsWith("\""))
                {
                    int end = path.IndexOf('"', 1);
                    path = end > 1 ? path.Substring(1, end - 1) : path.Trim('"');
                }
                else
                {
                    int exe = path.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                    if (exe > 0) path = path.Substring(0, exe + 4);
                }

                if (!File.Exists(path))
                    key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
            }
            catch { /* not fatal */ }
        }
    }

    internal sealed class TrayIcon : IDisposable
    {
        private readonly Forms.NotifyIcon icon;
        private readonly Forms.ToolStripMenuItem headsetItem;
        private readonly Forms.ToolStripMenuItem bothItem;
        private readonly Forms.ToolStripMenuItem soundbarItem;
        private bool hintShown;
        private string? lastText;

        public TrayIcon(Action open, Action<string> setOutputMode, Action exit)
        {
            var menu = DarkMenu.Create();
            menu.Items.Add("Open BackstageLoop", null, (_, _) => open());
            menu.Items.Add(new Forms.ToolStripSeparator());
            headsetItem = new Forms.ToolStripMenuItem("Headset only", null, (_, _) => setOutputMode(OutputModes.Headset));
            bothItem = new Forms.ToolStripMenuItem("Headset + soundbar", null, (_, _) => setOutputMode(OutputModes.Both));
            soundbarItem = new Forms.ToolStripMenuItem("Soundbar only (mute headset)", null, (_, _) => setOutputMode(OutputModes.Soundbar));
            menu.Items.Add(headsetItem);
            menu.Items.Add(bothItem);
            menu.Items.Add(soundbarItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Exit", null, (_, _) => exit());

            DarkMenu.StyleItems(menu);

            icon = new Forms.NotifyIcon
            {
                Text = "BackstageLoop " + MainWindow.AppVersion,
                Icon = AppIcon.ForTray(),
                ContextMenuStrip = menu,
                Visible = true
            };
            icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) open(); };
        }

        public void Update(string outputMode, bool running)
        {
            headsetItem.Checked = outputMode == OutputModes.Headset;
            bothItem.Checked = outputMode == OutputModes.Both;
            soundbarItem.Checked = outputMode == OutputModes.Soundbar;
            string name = "BackstageLoop " + MainWindow.AppVersion;
            string text = !running ? name
                : outputMode == OutputModes.Soundbar ? name + " - soundbar only"
                : name + " - headset + soundbar";
            // Each change makes Explorer redraw the notification area, so only send real changes.
            if (text != lastText)
            {
                lastText = text;
                icon.Text = text;
            }
        }

        public void ShowHintOnce()
        {
            if (hintShown) return;
            hintShown = true;
            const string title = "BackstageLoop";
            const string text = "Still running in the tray. Right-click the icon to exit.";
            // Modern toast; the old balloon only if Windows won't show the toast.
            if (!Toast.TryShow(title, text))
                icon.ShowBalloonTip(3000, title, text, Forms.ToolTipIcon.Info);
        }

        public void Dispose()
        {
            icon.Visible = false;
            icon.Dispose();
        }
    }

    /// <summary>Dark tray menu to match the app: near-black background, white text, orange checks.</summary>
    internal static class DarkMenu
    {
        private static readonly System.Drawing.Color Back = System.Drawing.Color.FromArgb(32, 32, 32);
        private static readonly System.Drawing.Color Hover = System.Drawing.Color.FromArgb(56, 56, 56);
        private static readonly System.Drawing.Color Border = System.Drawing.Color.FromArgb(58, 58, 58);
        private static readonly System.Drawing.Color Text = System.Drawing.Color.White;
        private static readonly System.Drawing.Color Accent = System.Drawing.Color.FromArgb(255, 140, 26);

        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public static Forms.ContextMenuStrip Create()
        {
            var menu = new Forms.ContextMenuStrip
            {
                Renderer = new Renderer(),
                BackColor = Back,
                ForeColor = Text,
                ShowImageMargin = false,
                ShowCheckMargin = true,
                Font = new System.Drawing.Font("Segoe UI", 9.5f),
                Padding = new Forms.Padding(2, 4, 2, 4)
            };
            // Rounded corners like native Windows 11 menus (ignored on Windows 10).
            menu.HandleCreated += (_, _) =>
            {
                int round = DWMWCP_ROUND;
                DwmSetWindowAttribute(menu.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
            };
            return menu;
        }

        public static void StyleItems(Forms.ContextMenuStrip menu)
        {
            foreach (Forms.ToolStripItem item in menu.Items)
            {
                item.ForeColor = Text;
                item.BackColor = Back;
                if (item is Forms.ToolStripMenuItem) item.Padding = new Forms.Padding(4, 5, 12, 5);
            }
        }

        private sealed class Renderer : Forms.ToolStripProfessionalRenderer
        {
            public Renderer() : base(new Colors()) { RoundedEdges = false; }

            protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = e.Item.Enabled ? Text : System.Drawing.Color.FromArgb(120, 120, 120);
                base.OnRenderItemText(e);
            }

            protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
            {
                var bounds = new System.Drawing.Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var fill = new System.Drawing.SolidBrush(e.Item.Selected && e.Item.Enabled ? Hover : Back);
                if (e.Item.Selected && e.Item.Enabled)
                {
                    using var path = RoundRect(bounds, 4);
                    e.Graphics.FillPath(fill, path);
                }
            }

            protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e)
            {
                // Orange tick instead of the default boxed check.
                var r = e.ImageRectangle;
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var pen = new System.Drawing.Pen(Accent, 2f)
                {
                    StartCap = System.Drawing.Drawing2D.LineCap.Round,
                    EndCap = System.Drawing.Drawing2D.LineCap.Round,
                    LineJoin = System.Drawing.Drawing2D.LineJoin.Round
                };
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
                g.DrawLines(pen, new[]
                {
                    new System.Drawing.PointF(cx - 5, cy),
                    new System.Drawing.PointF(cx - 1.5f, cy + 3.5f),
                    new System.Drawing.PointF(cx + 5, cy - 4)
                });
            }

            protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
            {
                int y = e.Item.Height / 2;
                using var pen = new System.Drawing.Pen(Border);
                e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
            }

            protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
            {
                using var pen = new System.Drawing.Pen(Border);
                e.Graphics.DrawRectangle(pen, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
            }

            private static System.Drawing.Drawing2D.GraphicsPath RoundRect(System.Drawing.Rectangle r, int radius)
            {
                int d = radius * 2;
                var path = new System.Drawing.Drawing2D.GraphicsPath();
                path.AddArc(r.X, r.Y, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                return path;
            }
        }

        private sealed class Colors : Forms.ProfessionalColorTable
        {
            public override System.Drawing.Color ToolStripDropDownBackground => Back;
            public override System.Drawing.Color ImageMarginGradientBegin => Back;
            public override System.Drawing.Color ImageMarginGradientMiddle => Back;
            public override System.Drawing.Color ImageMarginGradientEnd => Back;
            public override System.Drawing.Color MenuBorder => Border;
            public override System.Drawing.Color MenuItemBorder => Hover;
            public override System.Drawing.Color MenuItemSelected => Hover;
            public override System.Drawing.Color SeparatorDark => Border;
            public override System.Drawing.Color SeparatorLight => Back;
            public override System.Drawing.Color CheckBackground => Back;
            public override System.Drawing.Color CheckSelectedBackground => Hover;
            public override System.Drawing.Color CheckPressedBackground => Hover;
        }
    }
}
