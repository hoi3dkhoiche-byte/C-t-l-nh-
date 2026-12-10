using System.Runtime.InteropServices;

namespace ClientAPP;

public static class SfxService
{
    private const uint SND_ASYNC = 0x0001;
    private const uint SND_NODEFAULT = 0x0002;
    private const uint SND_MEMORY = 0x0004;

    [DllImport("winmm.dll", SetLastError = true)]
    private static extern bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);

    private static readonly byte[] _clickWav = BuildToneWav(frequency: 760f, durationMs: 42, volume: 0.28f, decay: 18f);
    private static readonly byte[] _moveWav = BuildToneWav(frequency: 195f, durationMs: 85, volume: 0.35f, decay: 12f);
    private static readonly byte[] _captureWav = BuildImpactWav(durationMs: 180, volume: 0.45f);
    private static readonly byte[] _rankUpWav = BuildRankUpFanfareWav();

    private static readonly GCHandle _clickHandle = GCHandle.Alloc(_clickWav, GCHandleType.Pinned);
    private static readonly GCHandle _moveHandle = GCHandle.Alloc(_moveWav, GCHandleType.Pinned);
    private static readonly GCHandle _captureHandle = GCHandle.Alloc(_captureWav, GCHandleType.Pinned);
    private static readonly GCHandle _rankUpHandle = GCHandle.Alloc(_rankUpWav, GCHandleType.Pinned);

    public static void PlayClick()
    {
        if (!AppSettings.Instance.SfxEnabled) return;
        PlayPinned(_clickHandle);
    }

    public static void PlayMove()
    {
        if (!AppSettings.Instance.SfxEnabled) return;
        PlayPinned(_moveHandle);
    }

    public static void PlayCapture()
    {
        if (!AppSettings.Instance.SfxEnabled) return;
        PlayPinned(_captureHandle);
    }

    public static void PlayRankUp()
    {
        if (!AppSettings.Instance.SfxEnabled) return;
        PlayPinned(_rankUpHandle);
    }

    private static void PlayPinned(GCHandle handle)
    {
        try
        {
            PlaySound(handle.AddrOfPinnedObject(), IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
        }
        catch
        {
            // Ignore audio playback failures
        }
    }

    private static byte[] BuildToneWav(float frequency, int durationMs, float volume, float decay)
    {
        const int sampleRate = 22050;
        int sampleCount = sampleRate * durationMs / 1000;
        return WriteWavHeaderAndSamples(sampleRate, sampleCount, i =>
        {
            float t = (float)i / sampleRate;
            float env = MathF.Exp(-t * decay);
            float wave = MathF.Sin(2f * MathF.PI * frequency * t) + 0.35f * MathF.Sin(4f * MathF.PI * frequency * t);
            return wave * env * volume;
        });
    }

    private static byte[] BuildImpactWav(int durationMs, float volume)
    {
        const int sampleRate = 22050;
        int sampleCount = sampleRate * durationMs / 1000;
        uint seed = 0x13579BDFu;
        return WriteWavHeaderAndSamples(sampleRate, sampleCount, i =>
        {
            float t = (float)i / sampleRate;
            float env = MathF.Exp(-t * 14f);
            seed = seed * 1664525u + 1013904223u;
            float noise = ((seed >> 16) / 32768f) - 1f;
            float thump = MathF.Sin(2f * MathF.PI * (120f - t * 260f) * t);
            return (thump * 0.65f + noise * 0.35f) * env * volume;
        });
    }

    private static byte[] BuildRankUpFanfareWav()
    {
        const int sampleRate = 22050;
        const int durationMs = 780;
        int sampleCount = sampleRate * durationMs / 1000;
        // Ascending heroic chord arpeggio: C5 -> E5 -> G5 -> C6
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
        return WriteWavHeaderAndSamples(sampleRate, sampleCount, i =>
        {
            float t = (float)i / sampleRate;
            float sum = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float start = n * 0.11f;
                if (t < start) continue;
                float lt = t - start;
                float env = MathF.Exp(-lt * 4.5f) * MathF.Min(1f, lt * 60f);
                sum += (MathF.Sin(2f * MathF.PI * notes[n] * lt) + 0.3f * MathF.Sin(4f * MathF.PI * notes[n] * lt)) * env;
            }
            return sum * 0.18f;
        });
    }

    private static byte[] WriteWavHeaderAndSamples(int sampleRate, int sampleCount, Func<int, float> sampleFn)
    {
        int dataSize = sampleCount * 2;
        var wav = new byte[44 + dataSize];
        using var ms = new MemoryStream(wav);
        using var bw = new BinaryWriter(ms);

        bw.Write("RIFF"u8);
        bw.Write(36 + dataSize);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // Mono
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataSize);

        for (int i = 0; i < sampleCount; i++)
        {
            float s = Math.Clamp(sampleFn(i), -1f, 1f);
            bw.Write((short)(s * short.MaxValue));
        }

        return wav;
    }
}

