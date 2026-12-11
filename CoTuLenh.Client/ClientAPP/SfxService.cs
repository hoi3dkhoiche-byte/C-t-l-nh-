using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace ClientAPP;

public static class SfxService
{
    private const uint SND_ASYNC = 0x0001;
    private const uint SND_NODEFAULT = 0x0002;
    private const uint SND_MEMORY = 0x0004;
    private const int MciChannelCount = 8;
    private static readonly string[] MovePrewarmFiles = { "soldiers_move.wav", "tank_move.wav", "warship_move.wav", "jet.wav" };
    private static readonly string[] PoolPrewarmFiles =
    {
        "soldiers_shoot.wav", "shoot_explo.wav", "anti_aircraft_shoot.wav",
        "explo.wav", "jet.wav", "click_1.wav", "click_2.wav"
    };

    private static readonly string[] MatchResultFiles = { "victory.wav", "match_defeated.wav", "rankup.wav" };

    private enum MciCmdKind
    {
        PlayPool,
        PlayMove,
        StopMoveImmediate,
        FadeOutMove,
        StopMatchResult
    }

    private readonly record struct MciCommand(MciCmdKind Kind, string? Path, long MoveGen);

    [DllImport("winmm.dll", SetLastError = true)]
    private static extern bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, IntPtr buffer, int bufferSize, IntPtr hwndCallback);

    private static readonly ConcurrentDictionary<string, string?> _pathCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly BlockingCollection<MciCommand> _mciQueue = new(boundedCapacity: 24);
    private static long _moveGeneration;
    private static readonly Thread _mciWorker = StartMciWorker();

    private static readonly byte[] _clickWav = BuildToneWav(frequency: 760f, durationMs: 42, volume: 0.28f, decay: 18f);
    private static readonly byte[] _moveWav = BuildToneWav(frequency: 195f, durationMs: 85, volume: 0.35f, decay: 12f);
    private static readonly byte[] _captureWav = BuildImpactWav(durationMs: 180, volume: 0.45f);
    private static readonly byte[] _rankUpWav = BuildRankUpFanfareWav();
    private static readonly byte[] _rankDropWav = BuildCadenceWav(new[] { 329.63f, 246.94f, 185.00f, 138.59f }, durationMs: 920, stepSec: 0.14f, decay: 3.1f, volume: 0.21f);
    private static readonly byte[] _victoryWav = BuildCadenceWav(new[] { 392.00f, 493.88f, 587.33f, 783.99f }, durationMs: 900, stepSec: 0.12f, decay: 3.6f, volume: 0.20f);
    private static readonly byte[] _defeatWav = BuildCadenceWav(new[] { 293.66f, 261.63f, 220.00f, 196.00f }, durationMs: 950, stepSec: 0.16f, decay: 3.2f, volume: 0.20f);

    private static readonly GCHandle _clickHandle = GCHandle.Alloc(_clickWav, GCHandleType.Pinned);
    private static readonly GCHandle _moveHandle = GCHandle.Alloc(_moveWav, GCHandleType.Pinned);
    private static readonly GCHandle _captureHandle = GCHandle.Alloc(_captureWav, GCHandleType.Pinned);
    private static readonly GCHandle _rankUpHandle = GCHandle.Alloc(_rankUpWav, GCHandleType.Pinned);
    private static readonly GCHandle _rankDropHandle = GCHandle.Alloc(_rankDropWav, GCHandleType.Pinned);
    private static readonly GCHandle _victoryHandle = GCHandle.Alloc(_victoryWav, GCHandleType.Pinned);
    private static readonly GCHandle _defeatHandle = GCHandle.Alloc(_defeatWav, GCHandleType.Pinned);

    private sealed class PoolAliasPair
    {
        public string AliasA = "";
        public string AliasB = "";
        public bool UseB;
    }

    private static Thread StartMciWorker()
    {
        var t = new Thread(() =>
        {
            int moveAliasSeq = 0;
            int poolAliasSeq = 0;
            var openedMoveAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var openedPoolAliases = new Dictionary<string, PoolAliasPair>(StringComparer.OrdinalIgnoreCase);
            string? activeMoveAlias = null;
            long latestMoveGen = 0;

            static bool TryOpenAlias(string path, string alias)
            {
                int err = mciSendString($"open \"{path}\" type mpegvideo alias {alias}", IntPtr.Zero, 0, IntPtr.Zero);
                if (err != 0 && path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                {
                    err = mciSendString($"open \"{path}\" type waveaudio alias {alias}", IntPtr.Zero, 0, IntPtr.Zero);
                }
                return err == 0;
            }

            string? EnsureMoveAlias(string path)
            {
                if (openedMoveAliases.TryGetValue(path, out string? existing))
                {
                    return existing;
                }

                string alias = $"SfxMov{moveAliasSeq++}";
                if (!TryOpenAlias(path, alias)) return null;

                openedMoveAliases[path] = alias;
                return alias;
            }

            string? NextPoolAlias(string path, bool prewarmOnly = false)
            {
                if (!openedPoolAliases.TryGetValue(path, out var pair))
                {
                    string aliasA = $"SfxP{poolAliasSeq++}";
                    if (!TryOpenAlias(path, aliasA)) return null;
                    pair = new PoolAliasPair { AliasA = aliasA };
                    openedPoolAliases[path] = pair;
                    if (prewarmOnly) return aliasA;
                }

                if (prewarmOnly) return pair.AliasA;

                if (!pair.UseB)
                {
                    pair.UseB = true;
                    return pair.AliasA;
                }

                if (string.IsNullOrEmpty(pair.AliasB))
                {
                    string aliasB = $"SfxP{poolAliasSeq++}";
                    if (TryOpenAlias(path, aliasB))
                    {
                        pair.AliasB = aliasB;
                    }
                    else
                    {
                        pair.AliasB = pair.AliasA;
                    }
                }

                pair.UseB = false;
                return pair.AliasB;
            }

            foreach (string file in MovePrewarmFiles)
            {
                string? p = FindSfxPath(file);
                if (p != null)
                {
                    try { EnsureMoveAlias(p); } catch { }
                }
            }

            foreach (string file in PoolPrewarmFiles)
            {
                string? p = FindSfxPath(file);
                if (p != null)
                {
                    try { NextPoolAlias(p, prewarmOnly: true); } catch { }
                }
            }

            foreach (MciCommand cmd in _mciQueue.GetConsumingEnumerable())
            {
                try
                {
                    switch (cmd.Kind)
                    {
                        case MciCmdKind.PlayPool:
                        {
                            if (string.IsNullOrEmpty(cmd.Path)) break;
                            string? alias = NextPoolAlias(cmd.Path);
                            if (alias != null)
                            {
                                mciSendString($"play {alias} from 0", IntPtr.Zero, 0, IntPtr.Zero);
                            }
                            break;
                        }

                        case MciCmdKind.PlayMove:
                        {
                            if (string.IsNullOrEmpty(cmd.Path)) break;
                            latestMoveGen = cmd.MoveGen;
                            if (activeMoveAlias != null)
                            {
                                mciSendString($"stop {activeMoveAlias}", IntPtr.Zero, 0, IntPtr.Zero);
                            }
                            string? alias = EnsureMoveAlias(cmd.Path);
                            if (alias != null)
                            {
                                activeMoveAlias = alias;
                                mciSendString($"setaudio {alias} volume to 1000", IntPtr.Zero, 0, IntPtr.Zero);
                                mciSendString($"play {alias} from 0", IntPtr.Zero, 0, IntPtr.Zero);
                            }
                            break;
                        }

                        case MciCmdKind.StopMoveImmediate:
                        {
                            if (activeMoveAlias != null)
                            {
                                mciSendString($"stop {activeMoveAlias}", IntPtr.Zero, 0, IntPtr.Zero);
                                activeMoveAlias = null;
                            }
                            break;
                        }

                        case MciCmdKind.FadeOutMove:
                        {
                            if (activeMoveAlias == null || cmd.MoveGen != latestMoveGen) break;
                            string alias = activeMoveAlias;
                            int[] vols = { 750, 480, 240, 80 };
                            foreach (int v in vols)
                            {
                                if (_mciQueue.Count > 0 || Volatile.Read(ref _moveGeneration) != cmd.MoveGen) break;
                                mciSendString($"setaudio {alias} volume to {v}", IntPtr.Zero, 0, IntPtr.Zero);
                                Thread.Sleep(55);
                            }
                            mciSendString($"stop {alias}", IntPtr.Zero, 0, IntPtr.Zero);
                            if (activeMoveAlias == alias) activeMoveAlias = null;
                            break;
                        }

                        case MciCmdKind.StopMatchResult:
                        {
                            foreach (string file in MatchResultFiles)
                            {
                                string? path = FindSfxPath(file);
                                if (path != null && openedPoolAliases.TryGetValue(path, out var pair))
                                {
                                    if (!string.IsNullOrEmpty(pair.AliasA))
                                    {
                                        mciSendString($"stop {pair.AliasA}", IntPtr.Zero, 0, IntPtr.Zero);
                                    }
                                    if (!string.IsNullOrEmpty(pair.AliasB))
                                    {
                                        mciSendString($"stop {pair.AliasB}", IntPtr.Zero, 0, IntPtr.Zero);
                                    }
                                }
                            }
                            break;
                        }
                    }
                }
                catch
                {
                    // Ignore audio device / MCI failures
                }
            }
        })
        {
            IsBackground = true,
            Name = "SfxMciWorker"
        };
        t.Start();
        return t;
    }

    private static string? FindSfxPath(string fileName)
    {
        return _pathCache.GetOrAdd(fileName, static name =>
        {
            string[] candidates =
            {
                Path.Combine(AppContext.BaseDirectory, "res", "sfx", name),
                Path.Combine(Directory.GetCurrentDirectory(), "res", "sfx", name),
                Path.Combine(AppContext.BaseDirectory, "sfx", name),
                Path.Combine(Directory.GetCurrentDirectory(), "sfx", name)
            };
            return candidates.FirstOrDefault(File.Exists);
        });
    }

    private static void PlayFileOrFallback(string fileName, GCHandle fallbackHandle, bool isMove = false)
    {
        if (!AppSettings.Instance.SfxEnabled) return;
        _ = _mciWorker;

        string? path = FindSfxPath(fileName);
        if (path != null)
        {
            if (isMove)
            {
                long gen = Interlocked.Increment(ref _moveGeneration);
                _mciQueue.TryAdd(new MciCommand(MciCmdKind.PlayMove, path, gen));
            }
            else
            {
                _mciQueue.TryAdd(new MciCommand(MciCmdKind.PlayPool, path, 0));
            }
            return;
        }

        PlayPinned(fallbackHandle);
    }

    public static void StopMoveLoop(bool fadeOut = true)
    {
        _ = _mciWorker;
        long gen = Volatile.Read(ref _moveGeneration);
        _mciQueue.TryAdd(new MciCommand(
            fadeOut ? MciCmdKind.FadeOutMove : MciCmdKind.StopMoveImmediate,
            null,
            gen));
    }

    public static void StopMatchResultAudio()
    {
        _ = _mciWorker;
        _mciQueue.TryAdd(new MciCommand(MciCmdKind.StopMatchResult, null, 0));
    }

    public static void ScheduleMoveFadeOut(int delayMs)
    {
        if (!AppSettings.Instance.SfxEnabled) return;
        long expectedGen = Volatile.Read(ref _moveGeneration);
        _ = Task.Delay(Math.Max(0, delayMs)).ContinueWith(_ =>
        {
            if (Volatile.Read(ref _moveGeneration) == expectedGen)
            {
                _mciQueue.TryAdd(new MciCommand(MciCmdKind.FadeOutMove, null, expectedGen));
            }
        });
    }

    public static void PlayClick() => PlayFileOrFallback("click_1.wav", _clickHandle);

    public static void PlaySelect() => PlayFileOrFallback("click_2.wav", _clickHandle);

    public static void PlayError() => PlayFileOrFallback("error_1.wav", _clickHandle);

    public static void PlayMove() => PlayFileOrFallback("soldiers_move.wav", _moveHandle, isMove: true);

    public static void PlayUnitMove(PieceKind kind)
    {
        string file = kind switch
        {
            PieceKind.AirForce => "jet.wav",
            PieceKind.Warship => "warship_move.wav",
            PieceKind.Tank or PieceKind.Artillery or PieceKind.Rocket or PieceKind.AntiAir => "tank_move.wav",
            _ => "soldiers_move.wav"
        };
        PlayFileOrFallback(file, _moveHandle, isMove: true);
    }

    public static void PlayCapture() => PlayFileOrFallback("explo.wav", _captureHandle);

    public static void PlayExplosion() => PlayFileOrFallback("explo.wav", _captureHandle);

    public static void PlayAirForceAttack() => PlayFileOrFallback("jet.wav", _captureHandle);

    public static void PlayAntiAirShoot() => PlayFileOrFallback("anti_aircraft_shoot.wav", _captureHandle);

    public static void PlayUnitAttack(PieceKind kind)
    {
        string file = kind switch
        {
            PieceKind.AirForce => "jet.wav",
            PieceKind.AntiAir => "anti_aircraft_shoot.wav",
            PieceKind.Tank or PieceKind.Artillery or PieceKind.Rocket or PieceKind.Warship => "shoot_explo.wav",
            _ => "soldiers_shoot.wav"
        };
        PlayFileOrFallback(file, _captureHandle);
    }

    public static void PlayBattleStart() => PlayFileOrFallback("battle_start.wav", _rankUpHandle);

    public static void PlayVictory() => PlayFileOrFallback("victory.wav", _victoryHandle);

    public static void PlayDefeat() => PlayFileOrFallback("match_defeated.wav", _defeatHandle);

    public static void PlayRankUp() => PlayFileOrFallback("rankup.wav", _rankUpHandle);

    public static void PlayRankDrop()
    {
        if (!AppSettings.Instance.SfxEnabled) return;
        PlayPinned(_rankDropHandle);
    }

    public static void PlayBoxOpen() => PlayFileOrFallback("box_open.wav", _captureHandle);

    public static void PlayBuy() => PlayFileOrFallback("buy.wav", _rankUpHandle);

    public static void PlayStartMatching() => PlayFileOrFallback("start_matching.wav", _clickHandle);

    public static void PlayStopMatching() => PlayFileOrFallback("stop_matching.wav", _clickHandle);

    public static void PlayMatchFound() => PlayFileOrFallback("match_found.wav", _rankUpHandle);

    public static void PlayMatchAccept() => PlayFileOrFallback("match_acp.wav", _clickHandle);

    public static void PlayMatchQuitOrDeny() => PlayFileOrFallback("match_deny_n_match_quit.wav", _clickHandle);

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
        // Ascending heroic chord arpeggio: C5 -> E5 -> G5 -> C6
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
        return BuildCadenceWav(notes, durationMs: 780, stepSec: 0.11f, decay: 4.5f, volume: 0.18f);
    }

    private static byte[] BuildCadenceWav(float[] notes, int durationMs, float stepSec, float decay, float volume)
    {
        const int sampleRate = 22050;
        int sampleCount = sampleRate * durationMs / 1000;
        return WriteWavHeaderAndSamples(sampleRate, sampleCount, i =>
        {
            float t = (float)i / sampleRate;
            float sum = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float start = n * stepSec;
                if (t < start) continue;
                float lt = t - start;
                float env = MathF.Exp(-lt * decay) * MathF.Min(1f, lt * 60f);
                sum += (MathF.Sin(2f * MathF.PI * notes[n] * lt) + 0.3f * MathF.Sin(4f * MathF.PI * notes[n] * lt)) * env;
            }
            return sum * volume;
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
