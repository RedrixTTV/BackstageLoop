using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using BackstageLoop.Shell;

namespace BackstageLoop
{
    public partial class App : System.Windows.Application
    {
        private const string MutexName = "BackstageLoop.SingleInstance";
        private const string ShowEventName = "BackstageLoop.ShowWindow";

        /// <summary>Set by the main window: unmutes the headset if BackstageLoop crashes in "Soundbar only".</summary>
        public static Action? EmergencyRelease;

        private Mutex? instanceMutex;
        private EventWaitHandle? showEvent;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Only one copy may run: two mirrors would both grab the soundbar.
            instanceMutex = new Mutex(true, MutexName, out bool isFirst);
            if (!isFirst)
            {
                try
                {
                    using var existing = EventWaitHandle.OpenExisting(ShowEventName);
                    existing.Set();
                }
                catch { /* the other copy is shutting down */ }
                Shutdown();
                return;
            }

            DispatcherUnhandledException += (_, args) =>
            {
                Log(args.Exception);
                args.Handled = true; // keep running: a UI glitch must not stop the soundbar or leave the headset muted
            };
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                if (args.ExceptionObject is Exception ex) Log(ex);
                try { EmergencyRelease?.Invoke(); } catch { /* best effort */ }
            };

            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

            // Moves settings left by older versions (including Creative Stage Arc, this app's old name) to the
            // current folder and removes their leftovers, then carries "Start with Windows" over and fixes an
            // entry that points at an old install.
            SettingsMigration.Run();
            StartupRegistration.Repair();

            var settings = AppSettings.Load();
            bool startHidden = e.Args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase))
                               || settings.StartMinimized;

            var window = new MainWindow(settings);
            MainWindow = window;
            if (!startHidden) window.Show();

            var listener = new Thread(() =>
            {
                while (showEvent.WaitOne())
                    Dispatcher.BeginInvoke(new Action(window.ShowFromTray));
            })
            { IsBackground = true, Name = "ShowWindowListener" };
            listener.Start();
        }

        /// <summary>Records an error the app recovered from, in %LocalAppData%\BackstageLoop\errors.log.</summary>
        public static void LogError(Exception ex) => Log(ex);

        private static void Log(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(AppSettings.Folder);
                File.AppendAllText(Path.Combine(AppSettings.Folder, "errors.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] v{BackstageLoop.MainWindow.AppVersion} {ex}\r\n\r\n");
            }
            catch { /* nowhere to write */ }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            showEvent?.Dispose();
            instanceMutex?.Dispose();
            base.OnExit(e);
        }
    }
}
