using NAudio.CoreAudioApi;

namespace BackstageLoop.Audio
{
    /// <summary>Mutes or unmutes a playback device the same way the Windows volume mixer does.</summary>
    public static class EndpointMute
    {
        public static bool? IsMuted(string deviceId)
        {
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                using MMDevice device = enumerator.GetDevice(deviceId);
                return device.AudioEndpointVolume.Mute;
            }
            catch { return null; } // device unplugged
        }

        public static bool SetMuted(string deviceId, bool muted)
        {
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                using MMDevice device = enumerator.GetDevice(deviceId);
                device.AudioEndpointVolume.Mute = muted;
                return true;
            }
            catch { return false; }
        }
    }
}
