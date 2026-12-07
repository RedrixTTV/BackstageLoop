using System;
using System.IO;
using System.Security;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace BackstageLoop.Shell
{
    /// <summary>
    /// Modern Windows 10/11 toast notifications (shown in the notification centre, with the app's name and icon),
    /// instead of the old tray balloon pop-up.
    /// A desktop app (not from the Store) needs an app ID registered for the user before Windows will show its
    /// toasts; that is a small registry key under HKCU\Software\Classes\AppUserModelId, written here and
    /// removed by the uninstaller.
    /// </summary>
    internal static class Toast
    {
        public const string AppId = "BackstageLoop";
        private const string KeyPath = @"Software\Classes\AppUserModelId\" + AppId;

        private static bool registered;

        private static void EnsureRegistered()
        {
            if (registered) return;
            using (var key = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                key.SetValue("DisplayName", "BackstageLoop");
                string? iconFile = AppIcon.FileForNotifications();
                if (iconFile != null) key.SetValue("IconUri", iconFile);
                else key.DeleteValue("IconUri", false);
            }
            registered = true;
        }

        /// <summary>Shows a toast. Returns false if Windows refused (e.g. very old builds), so the caller can fall back.</summary>
        public static bool TryShow(string title, string message)
        {
            try
            {
                EnsureRegistered();
                var xml = new XmlDocument();
                xml.LoadXml(
                    "<toast><visual><binding template=\"ToastGeneric\">" +
                    "<text>" + SecurityElement.Escape(title) + "</text>" +
                    "<text>" + SecurityElement.Escape(message) + "</text>" +
                    "</binding></visual></toast>");
                var toast = new ToastNotification(xml)
                {
                    // An information hint: don't keep it in the notification centre once it has gone.
                    ExpirationTime = DateTimeOffset.Now.AddMinutes(1)
                };
                ToastNotificationManager.CreateToastNotifier(AppId).Show(toast);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
