using System;
using System.Collections.Generic;
using System.Linq;
using NAudio.CoreAudioApi;

namespace BackstageLoop.Audio
{
    public sealed record AudioDevice(string Id, string Name, bool IsDefault);

    public static class DeviceService
    {
        public const string DefaultSourceId = "default";

        /// <summary>Active playback devices (headset DAC, soundbar, monitors...).</summary>
        /// <remarks>
        /// Runs every 2 seconds from the watchdog, so every COM device object is released straight away
        /// instead of piling up until the garbage collector gets round to it.
        /// </remarks>
        public static List<AudioDevice> GetOutputs()
        {
            var list = new List<AudioDevice>();
            using var enumerator = new MMDeviceEnumerator();
            string? defaultId = GetDefaultOutputId(enumerator);
            var collection = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            for (int i = 0; i < collection.Count; i++)
            {
                using MMDevice device = collection[i];
                list.Add(new AudioDevice(device.ID, device.FriendlyName, device.ID == defaultId));
            }
            return list.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static string? GetDefaultOutputId()
        {
            using var enumerator = new MMDeviceEnumerator();
            return GetDefaultOutputId(enumerator);
        }

        private static string? GetDefaultOutputId(MMDeviceEnumerator enumerator)
        {
            try
            {
                using MMDevice device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                return device.ID;
            }
            catch { return null; } // no playback devices at all
        }

        /// <summary>
        /// Words that only soundbars tend to have in their Windows device name, e.g. "Speakers (Creative Stage V2)",
        /// "Speakers (SB Katana V2)" or "Soundbar (Razer Leviathan V2)". Used when "Send to" is left on
        /// Auto-detect; any other device can be picked by hand.
        /// </summary>
        private static readonly string[] SoundbarHints =
        {
            "soundbar", "sound bar", "creative stage", "stage v2", "stage air", "katana", "leviathan"
        };

        public static AudioDevice? FindSoundbar(IEnumerable<AudioDevice> devices)
        {
            foreach (string hint in SoundbarHints)
            {
                var match = devices.FirstOrDefault(d => d.Name.Contains(hint, StringComparison.OrdinalIgnoreCase));
                if (match != null) return match;
            }
            return null;
        }
    }
}
