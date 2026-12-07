using System;
using System.Runtime.InteropServices;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace BackstageLoop.Audio
{
    /// <summary>
    /// Copies everything playing on one output (the headset DAC) to another (the soundbar, or any other playback device).
    /// Chain: WASAPI loopback -> buffer -> EQ -> channel map -> volume -> meter -> resampler -> WASAPI out.
    /// The source device is left completely untouched.
    /// </summary>
    public sealed class AudioMirror : IDisposable
    {
        private WasapiLoopbackCapture? capture;
        private WasapiOut? output;
        private BufferedWaveProvider? buffer;
        private VolumeSampleProvider? volumeProvider;
        private MeterSampleProvider? meter;
        private byte[] discard = Array.Empty<byte>();
        private float volume = 1f;
        private bool muted;
        private int latencyMs = 40;
        private bool meterEnabled = true;
        private long lastSoundTick = Environment.TickCount64;

        /// <summary>
        /// After this much pure digital silence from the headset, the soundbar stream stops running the
        /// EQ / volume / meter / resampler and just hands the device zeros. Timing is kept exactly the same
        /// (the buffered silence is still consumed), so the first sound afterwards is in sync and click-free.
        /// </summary>
        private const long SilenceBypassMs = 1000;

        public Equalizer Equalizer { get; } = new Equalizer();
        public bool IsRunning { get; private set; }
        public string? SourceName { get; private set; }
        public string? TargetName { get; private set; }
        public float Peak => meter?.Peak ?? 0f;

        /// <summary>Last time the captured audio was not pure digital silence.</summary>
        public DateTime LastSoundUtc =>
            DateTime.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64 - Volatile.Read(ref lastSoundTick));

        /// <summary>The level meter costs a little CPU per audio block; it only runs while someone can see it.</summary>
        public bool MeterEnabled
        {
            get => meterEnabled;
            set { meterEnabled = value; if (meter != null) meter.Enabled = value; }
        }

        private bool IsInputSilent() => Environment.TickCount64 - Volatile.Read(ref lastSoundTick) > SilenceBypassMs;

        /// <summary>True while both streams are actually moving audio.</summary>
        public bool Healthy =>
            IsRunning
            && output?.PlaybackState == PlaybackState.Playing
            && capture?.CaptureState == CaptureState.Capturing;

        /// <summary>Raised on an audio thread when a device disappears or a stream fails.</summary>
        public event Action<string>? Faulted;

        public void Start(string sourceId, string targetId, int latencyMs)
        {
            Stop();
            if (string.Equals(sourceId, targetId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The source and the soundbar are the same device, which would feed back on itself.");

            this.latencyMs = Math.Clamp(latencyMs, 10, 500);

            using var enumerator = new MMDeviceEnumerator();
            MMDevice source = enumerator.GetDevice(sourceId);
            MMDevice target = enumerator.GetDevice(targetId);

            try
            {
                capture = new WasapiLoopbackCapture(source);
                WaveFormat cf = capture.WaveFormat;
                if (cf.BitsPerSample != 32)
                    throw new NotSupportedException($"Unexpected capture format from {source.FriendlyName}: {cf}");

                buffer = new BufferedWaveProvider(WaveFormat.CreateIeeeFloatWaveFormat(cf.SampleRate, cf.Channels))
                {
                    BufferDuration = TimeSpan.FromSeconds(2),
                    DiscardOnBufferOverflow = true,
                    ReadFully = true // silence instead of stopping when nothing is playing
                };
                capture.DataAvailable += OnDataAvailable;
                capture.RecordingStopped += (_, e) =>
                {
                    if (e.Exception != null) Faulted?.Invoke($"Lost {source.FriendlyName}: {e.Exception.Message}");
                };

                WaveFormat tf;
                using (var probe = target.AudioClient) tf = probe.MixFormat;
                Equalizer.Configure(cf.SampleRate, cf.Channels);

                ISampleProvider chain = new EqualizerSampleProvider(buffer.ToSampleProvider(), Equalizer);
                if (cf.Channels != tf.Channels) chain = new ChannelMapSampleProvider(chain, tf.Channels);
                volumeProvider = new VolumeSampleProvider(chain) { Volume = muted ? 0f : volume };
                meter = new MeterSampleProvider(volumeProvider) { Enabled = meterEnabled };
                chain = meter;
                if (cf.SampleRate != tf.SampleRate) chain = new WdlResamplingSampleProvider(chain, tf.SampleRate);
                chain = new SilenceBypassSampleProvider(chain, buffer, IsInputSilent);

                output = new WasapiOut(target, AudioClientShareMode.Shared, true, this.latencyMs);
                output.PlaybackStopped += (_, e) =>
                {
                    if (e.Exception != null) Faulted?.Invoke($"Lost {target.FriendlyName}: {e.Exception.Message}");
                };
                output.Init(chain.ToWaveProvider());
                output.Play();
                capture.StartRecording();
            }
            catch
            {
                Stop();
                throw;
            }

            SourceName = source.FriendlyName;
            TargetName = target.FriendlyName;
            Volatile.Write(ref lastSoundTick, Environment.TickCount64);
            IsRunning = true;
        }

        private void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            var b = buffer;
            if (b == null || e.BytesRecorded == 0) return;

            // Note sound *before* queueing it, so the silence bypass can never swallow the start of a sound.
            // (Vectorised check: any sample whose bits aren't all zero.)
            if (MemoryMarshal.Cast<byte, int>(e.Buffer.AsSpan(0, e.BytesRecorded & ~3)).IndexOfAnyExcept(0) >= 0)
                Volatile.Write(ref lastSoundTick, Environment.TickCount64);

            b.AddSamples(e.Buffer, 0, e.BytesRecorded);

            // The DAC and the soundbar run on separate clocks, so the buffer slowly drifts.
            // When it grows well past the target, drop the excess so the soundbar never falls behind.
            if (b.BufferedDuration.TotalMilliseconds > latencyMs + 60)
            {
                int keepBytes = (int)((long)b.WaveFormat.AverageBytesPerSecond * latencyMs / 1000);
                int excess = b.BufferedBytes - keepBytes;
                excess -= excess % b.WaveFormat.BlockAlign;
                if (excess > 0)
                {
                    if (discard.Length < excess) discard = new byte[excess];
                    b.Read(discard, 0, excess);
                }
            }
        }

        public void SetVolume(float value)
        {
            volume = Math.Clamp(value, 0f, 1f);
            if (volumeProvider != null) volumeProvider.Volume = muted ? 0f : volume;
        }

        public void SetMuted(bool value)
        {
            muted = value;
            if (volumeProvider != null) volumeProvider.Volume = muted ? 0f : volume;
        }

        public void Stop()
        {
            IsRunning = false;
            if (capture != null)
            {
                capture.DataAvailable -= OnDataAvailable;
                try { capture.StopRecording(); } catch { }
                capture.Dispose();
                capture = null;
            }
            if (output != null)
            {
                try { output.Stop(); } catch { }
                output.Dispose();
                output = null;
            }
            buffer = null;
            volumeProvider = null;
            meter = null;
        }

        public void Dispose() => Stop();
    }
}
