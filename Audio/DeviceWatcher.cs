using System;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace BackstageLoop.Audio
{
    /// <summary>
    /// Lets Windows tell the app when playback devices are plugged in, unplugged, enabled, disabled
    /// or when the default output changes, instead of the app listing every device every 2 seconds.
    /// The callbacks only raise a flag (they arrive on a Windows audio thread, where calling back into
    /// the audio APIs is not allowed); the app's 2-second check does the actual work when it's set.
    /// </summary>
    public sealed class DeviceWatcher : IMMNotificationClient, IDisposable
    {
        private readonly MMDeviceEnumerator enumerator = new MMDeviceEnumerator();
        private int changed = 1; // start "changed" so the first check lists the devices
        private bool registered;

        public DeviceWatcher()
        {
            try { registered = enumerator.RegisterEndpointNotificationCallback(this) == 0; }
            catch { registered = false; }
        }

        /// <summary>False if Windows refused the registration; the app then falls back to checking every time.</summary>
        public bool IsWatching => registered;

        /// <summary>True once after any device change (and at start), then false until the next change.</summary>
        public bool TakeChanged() => Interlocked.Exchange(ref changed, 0) == 1;

        private void Flag() => Interlocked.Exchange(ref changed, 1);

        void IMMNotificationClient.OnDeviceStateChanged(string deviceId, DeviceState newState) => Flag();
        void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId) => Flag();
        void IMMNotificationClient.OnDeviceRemoved(string deviceId) => Flag();

        void IMMNotificationClient.OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
        {
            if (flow == DataFlow.Render) Flag();
        }

        // Fires for many small property updates; device renames are picked up by the once-a-minute full check.
        void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

        public void Dispose()
        {
            if (registered)
            {
                try { enumerator.UnregisterEndpointNotificationCallback(this); } catch { }
                registered = false;
            }
            enumerator.Dispose();
        }
    }
}
