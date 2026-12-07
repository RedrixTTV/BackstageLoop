using System;
using NAudio.Wave;

namespace BackstageLoop.Audio
{
    /// <summary>10-band peaking EQ with automatic pre-gain so boosts don't clip.</summary>
    public sealed class Equalizer
    {
        public static readonly float[] Frequencies = { 31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };
        private const double Q = 1.1;

        private readonly float[] gains = new float[Frequencies.Length];
        private Biquad[,] filters = new Biquad[0, 0];
        private int sampleRate = 48000;
        private int channels = 2;
        private float preamp = 1f;
        private int[] activeBands = Array.Empty<int>();
        private volatile bool dirty = true;

        public bool Enabled { get; set; } = true;
        public float[] Gains => (float[])gains.Clone();

        public void SetGain(int band, float db)
        {
            if (band < 0 || band >= gains.Length) return;
            gains[band] = Math.Clamp(db, -12f, 12f);
            dirty = true;
        }

        public void SetGains(float[] values)
        {
            for (int i = 0; i < gains.Length && i < values.Length; i++)
                gains[i] = Math.Clamp(values[i], -12f, 12f);
            dirty = true;
        }

        internal void Configure(int sampleRate, int channels)
        {
            this.sampleRate = sampleRate;
            this.channels = Math.Max(1, channels);
            filters = new Biquad[0, 0];
            dirty = true;
        }

        /// <summary>Runs on the audio thread.</summary>
        internal void Process(float[] buffer, int offset, int count)
        {
            if (dirty) Rebuild();
            if (!Enabled) return;

            // Bands at 0 dB don't change the sound, so they are skipped. With "Flat" the EQ costs nothing.
            int[] active = activeBands;
            if (active.Length == 0) return;

            var f = filters;
            int ch = channels;
            float pre = preamp;
            for (int i = 0; i < count; i++)
            {
                int c = i % ch;
                float s = buffer[offset + i] * pre;
                for (int k = 0; k < active.Length; k++) s = f[c, active[k]].Process(s);
                buffer[offset + i] = s > 1f ? 1f : (s < -1f ? -1f : s);
            }
        }

        private void Rebuild()
        {
            dirty = false;
            var f = filters;
            if (f.GetLength(0) != channels || f.GetLength(1) != Frequencies.Length)
            {
                f = new Biquad[channels, Frequencies.Length];
                for (int c = 0; c < channels; c++)
                    for (int b = 0; b < Frequencies.Length; b++)
                        f[c, b] = new Biquad();
            }

            float maxBoost = 0f;
            var active = new System.Collections.Generic.List<int>(Frequencies.Length);
            for (int b = 0; b < Frequencies.Length; b++)
            {
                float g = gains[b];
                maxBoost = Math.Max(maxBoost, g);
                double freq = Math.Min(Frequencies[b], sampleRate * 0.45);
                for (int c = 0; c < channels; c++) f[c, b].SetPeaking(sampleRate, freq, Q, g);
                if (g != 0f) active.Add(b);
            }
            preamp = (float)Math.Pow(10, -maxBoost / 20.0);
            filters = f;
            activeBands = active.ToArray();
        }

        /// <summary>RBJ audio-EQ-cookbook peaking filter. Coefficients can change without resetting state.</summary>
        private sealed class Biquad
        {
            private double b0 = 1, b1, b2, a1, a2, x1, x2, y1, y2;

            public void SetPeaking(double fs, double f0, double q, double db)
            {
                double a = Math.Pow(10, db / 40.0);
                double w0 = 2 * Math.PI * f0 / fs;
                double alpha = Math.Sin(w0) / (2 * q);
                double cos = Math.Cos(w0);
                double a0 = 1 + alpha / a;
                b0 = (1 + alpha * a) / a0;
                b1 = -2 * cos / a0;
                b2 = (1 - alpha * a) / a0;
                a1 = -2 * cos / a0;
                a2 = (1 - alpha / a) / a0;
            }

            public float Process(float x)
            {
                double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x;
                y2 = y1; y1 = y;
                return (float)y;
            }
        }
    }

    internal sealed class EqualizerSampleProvider : ISampleProvider
    {
        private readonly ISampleProvider source;
        private readonly Equalizer equalizer;

        public EqualizerSampleProvider(ISampleProvider source, Equalizer equalizer)
        {
            this.source = source;
            this.equalizer = equalizer;
        }

        public WaveFormat WaveFormat => source.WaveFormat;

        public int Read(float[] buffer, int offset, int count)
        {
            int read = source.Read(buffer, offset, count);
            equalizer.Process(buffer, offset, read);
            return read;
        }
    }

    /// <summary>Matches channel counts, e.g. a 7.1 virtual-surround headset down to the stereo soundbar.</summary>
    internal sealed class ChannelMapSampleProvider : ISampleProvider
    {
        private readonly ISampleProvider source;
        private readonly int inCh;
        private readonly int outCh;
        private float[] temp = Array.Empty<float>();

        public ChannelMapSampleProvider(ISampleProvider source, int outputChannels)
        {
            this.source = source;
            inCh = source.WaveFormat.Channels;
            outCh = outputChannels;
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, outCh);
        }

        public WaveFormat WaveFormat { get; }

        public int Read(float[] buffer, int offset, int count)
        {
            int frames = count / outCh;
            int need = frames * inCh;
            if (temp.Length < need) temp = new float[need];
            int framesRead = source.Read(temp, 0, need) / inCh;

            for (int f = 0; f < framesRead; f++)
            {
                int i = f * inCh;
                int o = offset + f * outCh;
                if (inCh == 1)
                {
                    for (int c = 0; c < outCh; c++) buffer[o + c] = temp[i];
                }
                else if (outCh == 2 && inCh >= 3)
                {
                    // Standard order is FL, FR, FC, LFE, ... so fold the centre (dialogue) into both sides.
                    float centre = temp[i + 2] * 0.707f;
                    buffer[o] = temp[i] + centre;
                    buffer[o + 1] = temp[i + 1] + centre;
                }
                else
                {
                    for (int c = 0; c < outCh; c++) buffer[o + c] = temp[i + (c % inCh)];
                }
            }
            return framesRead * outCh;
        }
    }

    internal sealed class MeterSampleProvider : ISampleProvider
    {
        private readonly ISampleProvider source;
        private volatile float peak;

        public MeterSampleProvider(ISampleProvider source) => this.source = source;

        /// <summary>When false (window hidden or another page), the level isn't measured at all.</summary>
        public volatile bool Enabled = true;

        public WaveFormat WaveFormat => source.WaveFormat;

        /// <summary>Peak since the UI last asked, 0..1.</summary>
        public float Peak
        {
            get
            {
                float p = peak;
                peak = p * 0.6f; // decay between UI polls
                return p;
            }
        }

        public int Read(float[] buffer, int offset, int count)
        {
            int read = source.Read(buffer, offset, count);
            if (!Enabled) return read;
            float max = 0f;
            for (int i = 0; i < read; i++)
            {
                float v = Math.Abs(buffer[offset + i]);
                if (v > max) max = v;
            }
            if (max > peak) peak = max;
            return read;
        }
    }

    /// <summary>
    /// Last stage before the soundbar. While the headset has been silent for a while, it skips the whole
    /// processing chain and outputs zeros, but still takes the matching amount of (silent) audio out of
    /// the buffer, so the delay between headset and soundbar is exactly what it would have been.
    /// When sound comes back the chain runs again; its filters have long settled to zero by then.
    /// </summary>
    internal sealed class SilenceBypassSampleProvider : ISampleProvider
    {
        private readonly ISampleProvider processed;
        private readonly BufferedWaveProvider input;
        private readonly Func<bool> isSilent;
        private readonly double inputBytesPerOutputSample;
        private readonly int blockAlign;
        private double owedBytes;
        private byte[] scratch = Array.Empty<byte>();

        public SilenceBypassSampleProvider(ISampleProvider processed, BufferedWaveProvider input, Func<bool> isSilent)
        {
            this.processed = processed;
            this.input = input;
            this.isSilent = isSilent;
            WaveFormat outFormat = processed.WaveFormat;
            inputBytesPerOutputSample = input.WaveFormat.AverageBytesPerSecond / (double)(outFormat.SampleRate * outFormat.Channels);
            blockAlign = input.WaveFormat.BlockAlign;
        }

        public WaveFormat WaveFormat => processed.WaveFormat;

        public int Read(float[] buffer, int offset, int count)
        {
            if (!isSilent())
            {
                owedBytes = 0;
                return processed.Read(buffer, offset, count);
            }

            owedBytes += count * inputBytesPerOutputSample;
            int bytes = (int)owedBytes;
            bytes -= bytes % blockAlign;
            owedBytes -= bytes;
            if (bytes > 0)
            {
                if (scratch.Length < bytes) scratch = new byte[bytes];
                input.Read(scratch, 0, bytes);
            }
            Array.Clear(buffer, offset, count);
            return count;
        }
    }
}
