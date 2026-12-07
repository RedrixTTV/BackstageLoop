using System;
using NAudio.CoreAudioApi;

namespace BackstageLoop.Audio
{
    /// <summary>
    /// Whether any app is actually making sound on a playback device, read from each app's own audio
    /// session meter (the per-app bars in Windows' volume mixer).
    /// </summary>
    /// <remarks>
    /// Used for one safety check: in "Soundbar only" the headset is muted, and on a few PCs the headset's
    /// driver then also silences the copy BackstageLoop takes. If apps are audibly playing to the headset
    /// while that copy stays silent, the mute is undone. If a driver's session meters also drop to zero
    /// when muted, this returns false and nothing happens, so it can never switch modes by mistake.
    /// It runs only while BackstageLoop has the headset muted, once every 2 seconds.
    /// </remarks>
    public static class SessionActivity
    {
        private const float AudiblePeak = 0.0005f; // about -66 dBFS: anything quieter is treated as silence

        public static bool AnyAppAudible(string deviceId)
        {
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                using MMDevice device = enumerator.GetDevice(deviceId);
                var sessions = device.AudioSessionManager.Sessions;
                uint self = (uint)Environment.ProcessId;
                bool audible = false;
                for (int i = 0; i < sessions.Count; i++)
                {
                    using AudioSessionControl session = sessions[i];
                    if (audible
                        || session.State != NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive
                        || session.GetProcessID == self)
                        continue;
                    if (session.AudioMeterInformation.MasterPeakValue > AudiblePeak) audible = true;
                }
                return audible;
            }
            catch
            {
                return false; // device gone or sessions unreadable: never act on a guess
            }
        }
    }
}
