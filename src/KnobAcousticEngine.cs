using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace NovaFSR
{
    public static class KnobAcousticEngine
    {
        private const int SampleRate = 44100;
        private const uint SND_ASYNC = 0x0001;
        private const uint SND_NODEFAULT = 0x0002;
        private const uint SND_MEMORY = 0x0004;

        private static readonly object PlayLock = new object();
        private static readonly Stopwatch Clock = Stopwatch.StartNew();

        private static readonly byte[] MinorTickWav;
        private static readonly byte[] MajorDetentWav;
        private static readonly byte[] EndStopWav;

        private static readonly GCHandle MinorTickHandle;
        private static readonly GCHandle MajorDetentHandle;
        private static readonly GCHandle EndStopHandle;

        private static readonly IntPtr MinorTickPtr;
        private static readonly IntPtr MajorDetentPtr;
        private static readonly IntPtr EndStopPtr;

        private static long _lastMinorMs = -1000;
        private static long _lastMajorMs = -1000;
        private static long _lastEndStopMs = -1000;

        public static bool IsMuted { get; set; }

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool PlaySoundW(IntPtr pszSound, IntPtr hmod, uint fdwSound);

        static KnobAcousticEngine()
        {
            MinorTickWav = SynthesizeMinorTick();
            MajorDetentWav = SynthesizeMajorDetent();
            EndStopWav = SynthesizeEndStop();

            MinorTickHandle = GCHandle.Alloc(MinorTickWav, GCHandleType.Pinned);
            MajorDetentHandle = GCHandle.Alloc(MajorDetentWav, GCHandleType.Pinned);
            EndStopHandle = GCHandle.Alloc(EndStopWav, GCHandleType.Pinned);

            MinorTickPtr = MinorTickHandle.AddrOfPinnedObject();
            MajorDetentPtr = MajorDetentHandle.AddrOfPinnedObject();
            EndStopPtr = EndStopHandle.AddrOfPinnedObject();
        }

        public static void PlayMinorTick()
        {
            if (IsMuted) return;
            lock (PlayLock)
            {
                long now = Clock.ElapsedMilliseconds;
                if (now - _lastMinorMs < 22 || now - _lastMajorMs < 18) return;
                _lastMinorMs = now;
                PlayPinned(MinorTickPtr);
            }
        }

        public static void PlayMajorDetent()
        {
            if (IsMuted) return;
            lock (PlayLock)
            {
                long now = Clock.ElapsedMilliseconds;
                if (now - _lastMajorMs < 12) return;
                _lastMajorMs = now;
                PlayPinned(MajorDetentPtr);
            }
        }

        public static void PlayEndStop()
        {
            if (IsMuted) return;
            lock (PlayLock)
            {
                long now = Clock.ElapsedMilliseconds;
                if (now - _lastEndStopMs < 75) return;
                _lastEndStopMs = now;
                PlayPinned(EndStopPtr);
            }
        }

        public static void PlayPreviewSequence()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    bool prevMuted = IsMuted;
                    // Preview always plays the mechanical sequence even if user is checking before unmuting
                    PlayPinnedDirect(MinorTickPtr);
                    Thread.Sleep(55);
                    PlayPinnedDirect(MinorTickPtr);
                    Thread.Sleep(60);
                    PlayPinnedDirect(MajorDetentPtr);
                    IsMuted = prevMuted;
                }
                catch { }
            });
        }

        internal static byte[] GetMinorTickWavBytes()
        {
            byte[] copy = new byte[MinorTickWav.Length];
            Buffer.BlockCopy(MinorTickWav, 0, copy, 0, MinorTickWav.Length);
            return copy;
        }

        internal static byte[] GetMajorDetentWavBytes()
        {
            byte[] copy = new byte[MajorDetentWav.Length];
            Buffer.BlockCopy(MajorDetentWav, 0, copy, 0, MajorDetentWav.Length);
            return copy;
        }

        internal static byte[] GetEndStopWavBytes()
        {
            byte[] copy = new byte[EndStopWav.Length];
            Buffer.BlockCopy(EndStopWav, 0, copy, 0, EndStopWav.Length);
            return copy;
        }

        private static void PlayPinned(IntPtr ptr)
        {
            try
            {
                PlaySoundW(ptr, IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
            }
            catch { }
        }

        private static void PlayPinnedDirect(IntPtr ptr)
        {
            try
            {
                PlaySoundW(ptr, IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
            }
            catch { }
        }

        private static byte[] SynthesizeMinorTick()
        {
            // ~18 ms horological watch-escapement micro-click
            int count = (int)(SampleRate * 0.018);
            double[] samples = new double[count];
            uint seed = 0x5A17C3E9u;
            double prevNoise = 0.0;

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / SampleRate;
                double env = Math.Exp(-t / 0.0026);

                // Crisp 0.8 ms filtered impulse burst
                double imp = 0.0;
                if (t < 0.00085)
                {
                    seed = seed * 1664525u + 1013904223u;
                    double white = ((seed >> 8) / 8388608.0) - 1.0;
                    double hp = white - 0.72 * prevNoise;
                    prevNoise = white;
                    imp = hp * Math.Exp(-t / 0.00032) * 0.90;
                }

                // Dual metallic hairspring / pallet-fork resonance (3850 Hz + 6200 Hz)
                double ring = 0.56 * Math.Sin(2.0 * Math.PI * 3850.0 * t)
                            + 0.34 * Math.Sin(2.0 * Math.PI * 6200.0 * t)
                            + 0.14 * Math.Sin(2.0 * Math.PI * 9100.0 * t) * Math.Exp(-t / 0.0012);

                samples[i] = (imp * 0.45 + ring * env * 0.75) * 0.30;
            }
            return EncodePcm16MonoWav(samples);
        }

        private static byte[] SynthesizeMajorDetent()
        {
            // ~38 ms two-stage mechanical detent "ka-da"
            int count = (int)(SampleRate * 0.038);
            double[] samples = new double[count];
            uint seed = 0x9E3779B9u;
            double prevNoise = 0.0;

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / SampleRate;

                // Stage 1: crisp brass latch release click (2400 Hz & 4900 Hz, tau = 3.5 ms)
                double env1 = Math.Exp(-t / 0.0035);
                double imp1 = 0.0;
                if (t < 0.0011)
                {
                    seed = seed * 1664525u + 1013904223u;
                    double white = ((seed >> 8) / 8388608.0) - 1.0;
                    double hp = white - 0.65 * prevNoise;
                    prevNoise = white;
                    imp1 = hp * Math.Exp(-t / 0.00038);
                }
                double click1 = imp1 * 0.42
                    + (0.58 * Math.Sin(2.0 * Math.PI * 2400.0 * t)
                     + 0.36 * Math.Sin(2.0 * Math.PI * 4900.0 * t)) * env1;

                // Stage 2: solid aluminum body thock delayed 3.5 ms (620 Hz & 1180 Hz, tau = 7.5 ms)
                double t2 = t - 0.0035;
                double thock = 0.0;
                if (t2 >= 0.0)
                {
                    double attack = 1.0 - Math.Exp(-t2 / 0.00055);
                    double env2 = attack * Math.Exp(-t2 / 0.0075);
                    double sweepFreq = 620.0 + 160.0 * Math.Exp(-t2 / 0.0028);
                    thock = (0.72 * Math.Sin(2.0 * Math.PI * sweepFreq * t2)
                           + 0.32 * Math.Sin(2.0 * Math.PI * 1180.0 * t2)) * env2;
                }

                samples[i] = (click1 * 0.56 + thock * 0.78) * 0.52;
            }
            return EncodePcm16MonoWav(samples);
        }

        private static byte[] SynthesizeEndStop()
        {
            // ~28 ms subtle rubberized end-stop bump
            int count = (int)(SampleRate * 0.028);
            double[] samples = new double[count];
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / SampleRate;
                double attack = 1.0 - Math.Exp(-t / 0.0008);
                double env = attack * Math.Exp(-t / 0.0060);
                double body = 0.78 * Math.Sin(2.0 * Math.PI * 340.0 * t)
                            + 0.28 * Math.Sin(2.0 * Math.PI * 780.0 * t) * Math.Exp(-t / 0.0032);
                samples[i] = body * env * 0.32;
            }
            return EncodePcm16MonoWav(samples);
        }

        private static byte[] EncodePcm16MonoWav(double[] samples)
        {
            int numSamples = samples.Length;
            int dataBytes = numSamples * 2;
            int totalBytes = 44 + dataBytes;
            byte[] wav = new byte[totalBytes];

            using (var ms = new MemoryStream(wav, true))
            using (var bw = new BinaryWriter(ms))
            {
                // RIFF header
                bw.Write((byte)'R'); bw.Write((byte)'I'); bw.Write((byte)'F'); bw.Write((byte)'F');
                bw.Write(36 + dataBytes);
                bw.Write((byte)'W'); bw.Write((byte)'A'); bw.Write((byte)'V'); bw.Write((byte)'E');

                // fmt chunk
                bw.Write((byte)'f'); bw.Write((byte)'m'); bw.Write((byte)'t'); bw.Write((byte)' ');
                bw.Write(16);               // PCM chunk size
                bw.Write((short)1);         // AudioFormat = PCM
                bw.Write((short)1);         // NumChannels = 1 (mono)
                bw.Write(SampleRate);       // SampleRate = 44100
                bw.Write(SampleRate * 2);   // ByteRate
                bw.Write((short)2);         // BlockAlign
                bw.Write((short)16);        // BitsPerSample

                // data chunk
                bw.Write((byte)'d'); bw.Write((byte)'a'); bw.Write((byte)'t'); bw.Write((byte)'a');
                bw.Write(dataBytes);

                for (int i = 0; i < numSamples; i++)
                {
                    double v = samples[i];
                    if (v > 0.98) v = 0.98;
                    else if (v < -0.98) v = -0.98;
                    short s = (short)Math.Round(v * 32767.0);
                    bw.Write(s);
                }
            }
            return wav;
        }
    }
}
