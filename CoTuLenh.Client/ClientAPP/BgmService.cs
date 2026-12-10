using System.Runtime.InteropServices;

namespace ClientAPP;

public static class BgmService
{
    private const string Alias = "LobbyBgm";
    private static readonly object _gate = new();
    private static bool _isOpen;
    private static bool _shouldBePlaying;

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, IntPtr buffer, int bufferSize, IntPtr hwndCallback);

    private static string? FindBgmPath()
    {
        string[] candidates =
        {
            Path.Combine(AppContext.BaseDirectory, "res", "lobby_bgm.mp3"),
            Path.Combine(Directory.GetCurrentDirectory(), "res", "lobby_bgm.mp3"),
            Path.Combine(AppContext.BaseDirectory, "lobby_bgm.mp3"),
            Path.Combine(Directory.GetCurrentDirectory(), "lobby_bgm.mp3")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public static void StartLobbyMusic()
    {
        lock (_gate)
        {
            _shouldBePlaying = true;
            string? path = FindBgmPath();
            if (path == null) return;

            try
            {
                if (!_isOpen)
                {
                    int err = mciSendString($"open \"{path}\" type mpegvideo alias {Alias}", IntPtr.Zero, 0, IntPtr.Zero);
                    if (err != 0) return;
                    _isOpen = true;
                }

                int vol = Math.Clamp(AppSettings.Instance.BgmVolume, 0, 100);
                if (vol <= 0)
                {
                    mciSendString($"stop {Alias}", IntPtr.Zero, 0, IntPtr.Zero);
                    return;
                }

                mciSendString($"play {Alias} repeat", IntPtr.Zero, 0, IntPtr.Zero);
                mciSendString($"setaudio {Alias} volume to {vol * 10}", IntPtr.Zero, 0, IntPtr.Zero);
            }
            catch
            {
                // Ignore audio errors on systems without MCI/audio devices
            }
        }
    }

    public static void SetVolume(int volumePercent)
    {
        int vol = Math.Clamp(volumePercent, 0, 100);
        lock (_gate)
        {
            if (!_shouldBePlaying) return;

            try
            {
                if (!_isOpen)
                {
                    if (vol <= 0) return;
                    string? path = FindBgmPath();
                    if (path == null) return;
                    if (mciSendString($"open \"{path}\" type mpegvideo alias {Alias}", IntPtr.Zero, 0, IntPtr.Zero) != 0)
                        return;
                    _isOpen = true;
                }

                if (vol <= 0)
                {
                    mciSendString($"pause {Alias}", IntPtr.Zero, 0, IntPtr.Zero);
                }
                else
                {
                    mciSendString($"play {Alias} repeat", IntPtr.Zero, 0, IntPtr.Zero);
                    mciSendString($"setaudio {Alias} volume to {vol * 10}", IntPtr.Zero, 0, IntPtr.Zero);
                }
            }
            catch
            {
                // Ignore audio errors
            }
        }
    }

    public static void Stop()
    {
        lock (_gate)
        {
            _shouldBePlaying = false;
            if (!_isOpen) return;

            try
            {
                mciSendString($"stop {Alias}", IntPtr.Zero, 0, IntPtr.Zero);
                mciSendString($"close {Alias}", IntPtr.Zero, 0, IntPtr.Zero);
            }
            catch
            {
                // Ignore audio errors
            }
            finally
            {
                _isOpen = false;
            }
        }
    }
}
